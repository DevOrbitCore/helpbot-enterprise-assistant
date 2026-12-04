"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { FeesDashboardResponse } from "@/types/erp";

function feeBadge(st: string) {
  if (st === "Paid") return "erp-badge-success";
  if (st === "Partial") return "erp-badge-warning";
  return "erp-badge-danger";
}

export function FeesView() {
  const { user } = useAuth();
  const role = user?.role || "student";
  const canManage = role === "hod" || role === "professor";

  const [data, setData] = useState<FeesDashboardResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    apiRequest<FeesDashboardResponse>("/api/fees")
      .then(setData)
      .catch((err) => setError(err instanceof Error ? err.message : "Could not load fee records."))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <div className="card"><p className="muted">Loading fee records...</p></div>;

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {data && (
        <>
          <div className="kpi-grid">
            <div className="kpi-card"><div className="kpi-label">Total Assigned Fees</div><div className="kpi-value">${Number(data.summary.total_assigned).toFixed(2)}</div></div>
            <div className="kpi-card"><div className="kpi-label">Paid Fees</div><div className="kpi-value accent">${Number(data.summary.total_paid).toFixed(2)}</div></div>
            <div className="kpi-card"><div className="kpi-label">Pending Items</div><div className="kpi-value">{data.summary.pending_count}</div></div>
            <div className="kpi-card"><div className="kpi-label">Outstanding Balance</div><div className="kpi-value crimson">${Number(data.summary.outstanding_balance).toFixed(2)}</div></div>
          </div>

          <section className="card">
            <div className="card-header">
              <div>
                <h3>{role === "student" ? "My Fee Breakdown" : "Student Fee Assignments"}</h3>
                <p className="card-subtitle">All fee records and demo payment statuses are retrieved live from the ERP database.</p>
              </div>
              {canManage && <Link className="btn btn-primary" href="/fees/new">Assign Fee</Link>}
            </div>

            {data.fees.length === 0 ? (
              <div className="empty-state">No fee assignments found.</div>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      {canManage && <th>Student</th>}
                      <th>Fee Title</th>
                      <th className="col-numeric">Assigned</th>
                      <th className="col-numeric">Paid</th>
                      <th className="col-numeric">Balance</th>
                      <th>Due Date</th>
                      <th>Status</th>
                      <th className="col-action">Action</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.fees.map((f) => (
                      <tr key={f.id}>
                        {canManage && (
                          <td>
                            <div className="cell-primary">{f.student_name}</div>
                            <div className="muted" style={{ fontSize: 11.5 }}>{f.student_code}</div>
                          </td>
                        )}
                        <td>
                          <div className="cell-primary">{f.title}</div>
                          <div className="muted" style={{ fontSize: 12 }}>{f.description}</div>
                        </td>
                        <td className="col-numeric">${Number(f.amount).toFixed(2)}</td>
                        <td className="col-numeric">${Number(f.paid_amount).toFixed(2)}</td>
                        <td className="col-numeric">${Number(f.balance_due).toFixed(2)}</td>
                        <td className="cell-nowrap">{f.due_date}</td>
                        <td><span className={`erp-badge ${feeBadge(f.status)}`}>{f.status}</span></td>
                        <td className="col-action">
                          {role === "student" && f.status !== "Paid" ? (
                            <Link className="btn btn-sm btn-primary" href={`/fees/${f.id}/pay`}>Pay Now (Demo)</Link>
                          ) : canManage ? (
                            <Link className="btn btn-sm" href={`/fees/${f.id}/edit`}>Edit</Link>
                          ) : (
                            <span className="muted">Settled</span>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="card">
            <div className="card-header">
              <div>
                <h3>Payment Transaction History (Simulated / Demo)</h3>
                <p className="card-subtitle">All recorded transactions are simulated demonstration receipts — no real payment provider is used.</p>
              </div>
            </div>
            {data.transactions.length === 0 ? (
              <div className="empty-state">No payment transactions recorded yet.</div>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Receipt Number</th>
                      {canManage && <th>Student</th>}
                      <th>Fee Item</th>
                      <th className="col-numeric">Amount</th>
                      <th>Gateway</th>
                      <th>Status</th>
                      <th>Date</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.transactions.map((t) => (
                      <tr key={t.id}>
                        <td><code>{t.receipt_number}</code></td>
                        {canManage && <td>{t.student_name}</td>}
                        <td className="cell-primary">{t.fee_title}</td>
                        <td className="col-numeric">${Number(t.amount).toFixed(2)}</td>
                        <td>{t.payment_method_label}</td>
                        <td><span className={`erp-badge ${t.status === "Success" ? "erp-badge-success" : "erp-badge-danger"}`}>{t.status}</span></td>
                        <td className="cell-nowrap">{t.created_at}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      )}
    </div>
  );
}
