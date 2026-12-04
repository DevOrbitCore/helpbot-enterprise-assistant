"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { FeeAssignmentItem, FeesDashboardResponse, PaymentTransactionItem } from "@/types/erp";

interface DemoPaymentResult {
  payment_status: "Success" | "Failed";
  message: string;
  transaction: PaymentTransactionItem;
  fee: FeeAssignmentItem;
}

export function DemoPaymentView({ feeId }: { feeId: number }) {
  const { refreshNotifications } = useAuth();
  const [fee, setFee] = useState<FeeAssignmentItem | null>(null);
  const [payAmount, setPayAmount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [processing, setProcessing] = useState(false);
  const [error, setError] = useState("");
  const [receiptResult, setReceiptResult] = useState<DemoPaymentResult | null>(null);

  useEffect(() => {
    apiRequest<FeesDashboardResponse>("/api/fees")
      .then((res) => {
        const found = res.fees.find((f) => f.id === feeId);
        if (!found) {
          setError("Fee assignment not found.");
        } else {
          setFee(found);
          setPayAmount(Number(found.balance_due));
        }
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Could not load fee details."))
      .finally(() => setLoading(false));
  }, [feeId]);

  async function submitPayment(outcome: "success" | "failure") {
    setProcessing(true);
    setError("");
    try {
      const result = await apiRequest<DemoPaymentResult>(`/api/fees/${feeId}/pay-demo`, {
        method: "POST",
        body: JSON.stringify({ amount: payAmount, outcome }),
      });
      setReceiptResult(result);
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Payment simulation failed.");
    } finally {
      setProcessing(false);
    }
  }

  return (
    <div>
      <div className="notice-box warning">
        <strong>Simulated Demo Payment Gateway:</strong> No real payment provider is connected. Do not enter
        real card numbers, CVV, or banking credentials. Choose a simulated outcome below to test database updates
        and receipt generation.
      </div>
      {error && <div className="notice-box danger">{error}</div>}
      {loading ? (
        <div className="card"><p className="muted">Loading fee details...</p></div>
      ) : receiptResult ? (
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Simulated Payment Receipt</h3>
              <p className="card-subtitle">{receiptResult.message}</p>
            </div>
            <span className={`erp-badge ${receiptResult.payment_status === "Success" ? "erp-badge-success" : "erp-badge-danger"}`}>
              {receiptResult.payment_status} (Demo)
            </span>
          </div>
          <dl className="erp-kv-list">
            <div className="erp-kv-row"><dt>Receipt Number</dt><dd><code>{receiptResult.transaction.receipt_number}</code></dd></div>
            <div className="erp-kv-row"><dt>Gateway</dt><dd>{receiptResult.transaction.payment_method_label}</dd></div>
            <div className="erp-kv-row"><dt>Amount</dt><dd>${Number(receiptResult.transaction.amount).toFixed(2)}</dd></div>
            <div className="erp-kv-row"><dt>Updated Fee Status</dt><dd>{receiptResult.fee.status}</dd></div>
            <div className="erp-kv-row"><dt>Timestamp</dt><dd>{receiptResult.transaction.created_at}</dd></div>
          </dl>
          <div className="erp-form-actions">
            <Link className="btn btn-primary" href="/fees">Return to Fee Dashboard</Link>
          </div>
        </section>
      ) : fee ? (
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Review &amp; Confirm Simulated Payment</h3>
              <p className="card-subtitle">{fee.title} — Due {fee.due_date}</p>
            </div>
          </div>
          <dl className="erp-kv-list" style={{ marginBottom: 18 }}>
            <div className="erp-kv-row"><dt>Total Assigned</dt><dd>${Number(fee.amount).toFixed(2)}</dd></div>
            <div className="erp-kv-row"><dt>Already Paid</dt><dd>${Number(fee.paid_amount).toFixed(2)}</dd></div>
            <div className="erp-kv-row"><dt>Remaining Balance</dt><dd><strong>${Number(fee.balance_due).toFixed(2)}</strong></dd></div>
          </dl>
          <form onSubmit={(e) => { e.preventDefault(); void submitPayment("success"); }}>
            <div className="erp-form-grid">
              <label className="erp-field">
                <span className="erp-field-label">Payment Amount (USD) *</span>
                <input type="number" min={1} max={fee.balance_due} step={0.01} className="erp-input" value={payAmount} onChange={(e) => setPayAmount(Number(e.target.value))} required />
              </label>
            </div>
            <div className="erp-form-actions">
              <button type="submit" className="btn btn-primary" disabled={processing}>{processing ? "Processing..." : "Simulate Successful Payment"}</button>
              <button type="button" className="btn btn-subtle-danger" disabled={processing} onClick={() => submitPayment("failure")}>Simulate Payment Failure</button>
              <Link className="btn" href="/fees">Cancel</Link>
            </div>
          </form>
        </section>
      ) : null}
    </div>
  );
}
