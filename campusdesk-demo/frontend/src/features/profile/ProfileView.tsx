"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { ProfileRecord } from "@/types/erp";

function statusClass(st: string) {
  if (st === "Approved") return "erp-badge-success";
  if (st === "Submitted") return "erp-badge-warning";
  if (st === "Rejected") return "erp-badge-danger";
  return "erp-badge-neutral";
}

export function ProfileView() {
  const { refreshNotifications } = useAuth();
  const [profile, setProfile] = useState<ProfileRecord | null>(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const loadProfile = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      setProfile(await apiRequest<ProfileRecord>("/api/profiles/me"));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load profile.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadProfile();
  }, [loadProfile]);

  async function submitToOffice() {
    if (!window.confirm("Submit your profile to the HOD office? It will be locked until reviewed.")) return;
    setSubmitting(true);
    setError("");
    setSuccessMsg("");
    try {
      const updated = await apiRequest<ProfileRecord>("/api/profiles/me/submit", { method: "POST" });
      setProfile(updated);
      setSuccessMsg("Profile submitted to the HOD office and locked for verification.");
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to submit profile.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      {loading && <div className="card"><p className="muted">Loading profile...</p></div>}

      {!loading && profile && (
        <>
          {profile.status === "Rejected" && (
            <div className="notice-box danger">
              <strong>Profile Returned for Revision:</strong>{" "}
              {profile.rejection_reason || "Please review your details and resubmit to the office."}
            </div>
          )}
          {profile.status === "Submitted" && (
            <div className="notice-box warning">
              Your profile has been submitted to the HOD Office and is currently locked while under review.
            </div>
          )}
          {profile.status === "Approved" && profile.profile_type !== "hod" && (
            <div className="notice-box success">
              Your profile is approved and locked. Contact the HOD office if reopening is required.
            </div>
          )}

          <section className="card">
            <div className="card-header">
              <div>
                <h3>{profile.full_name}</h3>
                <p className="card-subtitle">
                  {profile.email} · {profile.department_name || "General Administration"}
                </p>
              </div>
              <div className="toolbar">
                <span className={`erp-badge ${statusClass(profile.status)}`}>{profile.status}</span>
                {profile.is_editable && (
                  <Link className="btn btn-sm" href="/profile/edit">
                    Edit Profile
                  </Link>
                )}
                {profile.is_editable && profile.profile_type !== "hod" && (
                  <button
                    type="button"
                    className="btn btn-sm btn-primary"
                    disabled={submitting}
                    onClick={submitToOffice}
                  >
                    {submitting ? "Submitting..." : "Submit to Office"}
                  </button>
                )}
              </div>
            </div>

            <dl className="erp-kv-list">
              <div className="erp-kv-row"><dt>Username</dt><dd><code>{profile.username}</code></dd></div>
              <div className="erp-kv-row"><dt>Role</dt><dd style={{ textTransform: "capitalize" }}>{profile.role}</dd></div>
              {profile.profile_type === "student" && (
                <>
                  <div className="erp-kv-row"><dt>Student ID</dt><dd><span className="erp-code-pill">{profile.student_code}</span></dd></div>
                  <div className="erp-kv-row"><dt>Program</dt><dd>{profile.program || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Academic Year</dt><dd>{profile.academic_year || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Phone</dt><dd>{profile.phone || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Address</dt><dd>{profile.address || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Guardian Contact</dt><dd>{profile.guardian_contact || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Bio</dt><dd>{profile.bio || "—"}</dd></div>
                </>
              )}
              {profile.profile_type === "professor" && (
                <>
                  <div className="erp-kv-row"><dt>Professor ID</dt><dd><span className="erp-code-pill">{profile.professor_code}</span></dd></div>
                  <div className="erp-kv-row"><dt>Designation</dt><dd>{profile.designation || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Qualification</dt><dd>{profile.qualification || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Specialization</dt><dd>{profile.specialization || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Phone</dt><dd>{profile.phone || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Office Location</dt><dd>{profile.office_location || "Not specified"}</dd></div>
                  <div className="erp-kv-row"><dt>Bio</dt><dd>{profile.bio || "—"}</dd></div>
                </>
              )}
            </dl>
          </section>

          {profile.assigned_courses && profile.assigned_courses.length > 0 && (
            <section className="card">
              <div className="card-header"><h3>Assigned Courses</h3></div>
              <div className="table-wrap">
                <table className="data-table">
                  <thead><tr><th>Code</th><th>Course Name</th><th>Status</th></tr></thead>
                  <tbody>
                    {profile.assigned_courses.map((c) => (
                      <tr key={c.id}>
                        <td><span className="erp-code-pill">{c.code}</span></td>
                        <td className="cell-primary">{c.name}</td>
                        <td><span className="erp-badge erp-badge-info">{c.status}</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {profile.history && profile.history.length > 0 && (
            <section className="card">
              <div className="card-header"><h3>Verification History</h3></div>
              <div className="table-wrap">
                <table className="data-table">
                  <thead><tr><th>Action</th><th>Actor</th><th>Notes</th><th>Timestamp</th></tr></thead>
                  <tbody>
                    {profile.history.map((h) => (
                      <tr key={h.id}>
                        <td><span className={`erp-badge ${statusClass(h.action)}`}>{h.action}</span></td>
                        <td>{h.actor_name || "System"}</td>
                        <td>{h.reason || "—"}</td>
                        <td className="cell-nowrap">{h.created_at}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}
        </>
      )}
    </div>
  );
}
