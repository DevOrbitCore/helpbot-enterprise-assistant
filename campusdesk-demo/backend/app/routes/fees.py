"""Fee assignment management, student fee dashboard, and simulated demo payment gateway routes."""

from __future__ import annotations

import secrets
from datetime import datetime, timezone
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request, status
from pydantic import BaseModel, Field

from app.database import ERPDatabase, row_to_dict, rows_to_list
from app.security import get_current_user, require_roles

router = APIRouter(prefix="/api/fees", tags=["fees"])


class FeeCreateRequest(BaseModel):
    student_id: int
    title: str = Field(..., min_length=3, max_length=160)
    description: str = Field(default="", max_length=1000)
    amount: float = Field(..., gt=0)
    due_date: str = Field(..., min_length=4, max_length=40)


class FeeUpdateRequest(BaseModel):
    title: str | None = Field(default=None, min_length=3, max_length=160)
    description: str | None = Field(default=None, max_length=1000)
    amount: float | None = Field(default=None, gt=0)
    due_date: str | None = Field(default=None, min_length=4, max_length=40)


class SimulatedPaymentRequest(BaseModel):
    """Simulated demo payment request. Never accepts or stores real card/CVV/bank data."""

    amount: float = Field(..., gt=0)
    outcome: str = Field(default="success", regex="^(success|failure)$")


@router.get("")
def list_fees(
    request: Request,
    current_user: dict[str, Any] = Depends(get_current_user),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    role = current_user["role"]
    uid = current_user["id"]

    with db.transaction() as conn:
        if role == "student":
            fees = rows_to_list(
                conn.execute(
                    """
                    SELECT f.*, u.full_name AS assigned_by_name,
                           ROUND(f.amount - f.paid_amount, 2) AS balance_due
                    FROM fee_assignments f
                    JOIN users u ON u.id = f.assigned_by
                    WHERE f.student_id = ?
                    ORDER BY CASE f.status WHEN 'Pending' THEN 0 WHEN 'Partial' THEN 1 ELSE 2 END, f.due_date ASC
                    """,
                    (uid,),
                ).fetchall()
            )
            txns = rows_to_list(
                conn.execute(
                    """
                    SELECT t.*, f.title AS fee_title
                    FROM payment_transactions t
                    JOIN fee_assignments f ON f.id = t.fee_assignment_id
                    WHERE t.student_id = ?
                    ORDER BY t.created_at DESC
                    """,
                    (uid,),
                ).fetchall()
            )
        elif role == "professor":
            fees = rows_to_list(
                conn.execute(
                    """
                    SELECT f.*, s.full_name AS student_name, sp.student_code,
                           a.full_name AS assigned_by_name,
                           ROUND(f.amount - f.paid_amount, 2) AS balance_due
                    FROM fee_assignments f
                    JOIN users s ON s.id = f.student_id
                    LEFT JOIN student_profiles sp ON sp.user_id = s.id
                    JOIN users a ON a.id = f.assigned_by
                    WHERE f.assigned_by = ?
                    ORDER BY f.created_at DESC
                    """,
                    (uid,),
                ).fetchall()
            )
            txns = rows_to_list(
                conn.execute(
                    """
                    SELECT t.*, f.title AS fee_title, s.full_name AS student_name
                    FROM payment_transactions t
                    JOIN fee_assignments f ON f.id = t.fee_assignment_id
                    JOIN users s ON s.id = t.student_id
                    WHERE f.assigned_by = ?
                    ORDER BY t.created_at DESC
                    """,
                    (uid,),
                ).fetchall()
            )
        else:
            fees = rows_to_list(
                conn.execute(
                    """
                    SELECT f.*, s.full_name AS student_name, sp.student_code,
                           a.full_name AS assigned_by_name,
                           ROUND(f.amount - f.paid_amount, 2) AS balance_due
                    FROM fee_assignments f
                    JOIN users s ON s.id = f.student_id
                    LEFT JOIN student_profiles sp ON sp.user_id = s.id
                    JOIN users a ON a.id = f.assigned_by
                    ORDER BY f.created_at DESC
                    """
                ).fetchall()
            )
            txns = rows_to_list(
                conn.execute(
                    """
                    SELECT t.*, f.title AS fee_title, s.full_name AS student_name
                    FROM payment_transactions t
                    JOIN fee_assignments f ON f.id = t.fee_assignment_id
                    JOIN users s ON s.id = t.student_id
                    ORDER BY t.created_at DESC
                    """
                ).fetchall()
            )

    for t in txns:
        t["is_simulated"] = bool(t["is_simulated"])

    total_assigned = round(sum(float(f["amount"]) for f in fees), 2)
    total_paid = round(sum(float(f["paid_amount"]) for f in fees), 2)
    outstanding = round(max(0.0, total_assigned - total_paid), 2)

    return {
        "summary": {
            "total_assigned": total_assigned,
            "total_paid": total_paid,
            "pending_count": sum(1 for f in fees if f["status"] != "Paid"),
            "outstanding_balance": outstanding,
        },
        "fees": fees,
        "transactions": txns,
    }


@router.post("", status_code=status.HTTP_201_CREATED)
def create_fee_assignment(
    payload: FeeCreateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        student = conn.execute("SELECT id, role FROM users WHERE id = ?", (payload.student_id,)).fetchone()
        if student is None or student["role"] != "student":
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Target student account not found.")

        cur = conn.execute(
            """
            INSERT INTO fee_assignments (student_id, assigned_by, title, description, amount, paid_amount, due_date, status)
            VALUES (?, ?, ?, ?, ?, 0, ?, 'Pending')
            """,
            (
                payload.student_id,
                current_user["id"],
                payload.title.strip(),
                payload.description.strip(),
                round(payload.amount, 2),
                payload.due_date.strip(),
            ),
        )
        row = conn.execute("SELECT * FROM fee_assignments WHERE id = ?", (cur.lastrowid,)).fetchone()
    return row_to_dict(row) or {}


@router.put("/{fee_id}")
def update_fee_assignment(
    fee_id: int,
    payload: FeeUpdateRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("hod", "professor")),
) -> dict[str, Any]:
    db: ERPDatabase = request.app.state.db
    with db.transaction() as conn:
        existing = conn.execute("SELECT * FROM fee_assignments WHERE id = ?", (fee_id,)).fetchone()
        if existing is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Fee assignment not found.")
        if current_user["role"] == "professor" and existing["assigned_by"] != current_user["id"]:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only update fee assignments you created.")
        if payload.amount is not None and payload.amount < existing["paid_amount"]:
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail="New amount cannot be less than the amount already paid.",
            )

        new_amount = round(payload.amount, 2) if payload.amount is not None else existing["amount"]
        paid = existing["paid_amount"]
        new_status = "Paid" if paid >= new_amount else ("Partial" if paid > 0 else "Pending")

        conn.execute(
            """
            UPDATE fee_assignments
            SET title = COALESCE(?, title),
                description = COALESCE(?, description),
                amount = ?,
                due_date = COALESCE(?, due_date),
                status = ?,
                updated_at = datetime('now')
            WHERE id = ?
            """,
            (payload.title, payload.description, new_amount, payload.due_date, new_status, fee_id),
        )
        updated = conn.execute("SELECT * FROM fee_assignments WHERE id = ?", (fee_id,)).fetchone()
    return row_to_dict(updated) or {}


@router.post("/{fee_id}/pay-demo", status_code=status.HTTP_201_CREATED)
def process_demo_payment(
    fee_id: int,
    payload: SimulatedPaymentRequest,
    request: Request,
    current_user: dict[str, Any] = Depends(require_roles("student")),
) -> dict[str, Any]:
    """Process a strictly simulated demo payment and generate an audit receipt."""
    db: ERPDatabase = request.app.state.db
    uid = current_user["id"]

    with db.transaction() as conn:
        fee = conn.execute("SELECT * FROM fee_assignments WHERE id = ?", (fee_id,)).fetchone()
        if fee is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="Fee assignment not found.")
        if fee["student_id"] != uid:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail="You can only pay your own assigned fees.")
        if fee["status"] == "Paid":
            raise HTTPException(status_code=status.HTTP_409_CONFLICT, detail="This fee is already fully paid.")

        balance = round(float(fee["amount"]) - float(fee["paid_amount"]), 2)
        pay_amount = round(float(payload.amount), 2)
        if pay_amount > balance + 0.001:
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail=f"Payment amount (${pay_amount:.2f}) exceeds remaining balance (${balance:.2f}).",
            )

        stamp = datetime.now(timezone.utc).strftime("%Y%m%d%H%M%S")
        receipt_no = f"DEMO-RCPT-{stamp}-{secrets.token_hex(3).upper()}"

        if payload.outcome == "failure":
            cur = conn.execute(
                """
                INSERT INTO payment_transactions
                    (receipt_number, fee_assignment_id, student_id, amount, status, payment_method_label, is_simulated, failure_reason)
                VALUES (?, ?, ?, ?, 'Failed', 'Simulated Demo Gateway', 1, 'Simulated payment failure scenario triggered by user')
                """,
                (receipt_no, fee_id, uid, pay_amount),
            )
            txn = row_to_dict(conn.execute("SELECT * FROM payment_transactions WHERE id = ?", (cur.lastrowid,)).fetchone()) or {}
            txn["is_simulated"] = True
            return {
                "payment_status": "Failed",
                "message": "Simulated payment failed. No balance was deducted.",
                "transaction": txn,
                "fee": row_to_dict(fee),
            }

        new_paid = round(float(fee["paid_amount"]) + pay_amount, 2)
        new_status = "Paid" if new_paid >= float(fee["amount"]) - 0.001 else "Partial"
        conn.execute(
            """
            UPDATE fee_assignments
            SET paid_amount = ?, status = ?, updated_at = datetime('now')
            WHERE id = ?
            """,
            (new_paid, new_status, fee_id),
        )
        cur = conn.execute(
            """
            INSERT INTO payment_transactions
                (receipt_number, fee_assignment_id, student_id, amount, status, payment_method_label, is_simulated, failure_reason)
            VALUES (?, ?, ?, ?, 'Success', 'Simulated Demo Gateway', 1, '')
            """,
            (receipt_no, fee_id, uid, pay_amount),
        )
        txn = row_to_dict(conn.execute("SELECT * FROM payment_transactions WHERE id = ?", (cur.lastrowid,)).fetchone()) or {}
        txn["is_simulated"] = True
        updated_fee = row_to_dict(conn.execute("SELECT * FROM fee_assignments WHERE id = ?", (fee_id,)).fetchone()) or {}
        updated_fee["balance_due"] = round(float(updated_fee["amount"]) - float(updated_fee["paid_amount"]), 2)

    return {
        "payment_status": "Success",
        "message": f"Simulated demo payment of ${pay_amount:.2f} completed. Receipt {receipt_no} generated.",
        "transaction": txn,
        "fee": updated_fee,
    }
