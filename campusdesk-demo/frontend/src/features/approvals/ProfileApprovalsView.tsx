"use client";

import React, { useCallback, useEffect, useState } from "react";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { ProfileRecord } from "@/types/erp";

function badgeClass(st: string) {
  if (st === "Approved") return "erp-badge-success";
  if (st === "Submitted") return "erp-badge-warning";
  if (st === "Rejected") return "erp-badge-danger";
  return "erp-badge-neutral";
}

export function ProfileApprovalsView() {
  const { refreshNotifications } = useAuth();
  const [profiles, setProfiles] = useState<ProfileRecord[]>([]);
  const [typeFilter, setTypeFilter] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const loadProfiles = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const params = new URLSearchParams();
      if (typeFilter) params.set("profile_type", typeFilter);
      if (statusFilter) params.set("status", statusFilter);
      const qs = params.toString() ? `?${params.toString()}` : "";
      setProfiles(await apiRequest<ProfileRecord[]>(`/api/profiles/review${qs}`));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load profiles.");
    } finally {
      setLoading(false);
    }
  }, [typeFilter, statusFilter]);

  useEffect(() => {
    void loadProfiles();
  }, [loadProfiles]);

  async function approveProfile(p: ProfileRecord) {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/approve`, {
        method: "POST",
        body: JSON.stringify({ reason: "Approved by HOD" }),
      });
      setSuccessMsg(`Approved profile for ${p.full_name}.`);
      await loadProfiles();
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Approval failed.");
    }
  }

  async function rejectProfile(p: ProfileRecord) {
    const reason = window.prompt(`Enter rejection reason for ${p.full_name}:`);
    if (!reason || !reason.trim()) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/reject`, {
        method: "POST",
        body: JSON.stringify({ reason: reason.trim() }),
      });
      setSuccessMsg(`Rejected profile for ${p.full_name} and unlocked it for revision.`);
      await loadProfiles();
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Rejection failed.");
    }
  }

  async function reopenProfile(p: ProfileRecord) {
    if (!window.confirm(`Reopen ${p.full_name}'s profile back to Draft so it can be edited?`)) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/reopen`, {
        method: "POST",
        body: JSON.stringify({ reason: "Reopened by HOD for updates" }),
      });
      setSuccessMsg(`Reopened profile for ${p.full_name}.`);
      await loadProfiles();
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Reopen failed.");
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>Student &amp; Professor Profile Approvals</h3>
            <p className="card-subtitle">Review submitted profiles, approve, reject with feedback, or reopen locked records.</p>
          </div>
          <div className="toolbar">
            <select className="erp-select" style={{ width: 145 }} value={typeFilter} onChange={(e) => setTypeFilter(e.target.value)}>
              <option value="">All Types</option>
              <option value="student">Students</option>
              <option value="professor">Professors</option>
            </select>
            <select className="erp-select" style={{ width: 145 }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">All Statuses</option>
              <option value="Submitted">Submitted</option>
              <option value="Approved">Approved</option>
              <option value="Rejected">Rejected</option>
              <option value="Draft">Draft</option>
            </select>
          </div>
        </div>

        {loading ? (
          <div className="empty-state">Loading profiles...</div>
        ) : profiles.length === 0 ? (
          <div className="empty-state">No profiles match the selected filters.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Type</th>
                  <th>ID Code</th>
                  <th>Name &amp; Email</th>
                  <th>Department / Details</th>
                  <th>Status</th>
                  <th className="col-action">Workflow Actions</th>
                </tr>
              </thead>
              <tbody>
                {profiles.map((p) => (
                  <tr key={`${p.profile_type}-${p.id}`}>
                    <td style={{ textTransform: "capitalize" }}>{p.profile_type}</td>
                    <td><span className="erp-code-pill">{p.student_code || p.professor_code}</span></td>
                    <td>
                      <div className="cell-primary">{p.full_name}</div>
                      <div className="muted" style={{ fontSize: 12 }}>{p.email}</div>
                    </td>
                    <td>
                      <div>{p.department_name || "—"}</div>
                      <div className="muted" style={{ fontSize: 12 }}>
                        {p.profile_type === "student" ? p.program || "No program" : p.designation || "No designation"}
                      </div>
                    </td>
                    <td><span className={`erp-badge ${badgeClass(p.status)}`}>{p.status}</span></td>
                    <td className="col-action">
                      <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                        {p.status === "Submitted" && (
                          <>
                            <button type="button" className="btn btn-sm btn-primary" onClick={() => approveProfile(p)}>Approve</button>
                            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => rejectProfile(p)}>Reject</button>
                          </>
                        )}
                        {(p.status === "Approved" || p.status === "Submitted") && (
                          <button type="button" className="btn btn-sm" onClick={() => reopenProfile(p)}>Reopen</button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
