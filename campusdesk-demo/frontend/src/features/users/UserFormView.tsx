"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import type { Department, UserListItem, UserRole } from "@/types/erp";

export function UserFormView({ userId }: { userId?: number }) {
  const router = useRouter();
  const isEdit = Boolean(userId);

  const [departments, setDepartments] = useState<Department[]>([]);
  const [saving, setSaving] = useState(false);
  const [resetting, setResetting] = useState(false);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  const [newPassword, setNewPassword] = useState("");

  const [form, setForm] = useState({
    full_name: "",
    username: "",
    email: "",
    role: "student" as UserRole,
    department_id: "" as string | number,
    password: "",
    program: "",
    academic_year: "Year 1 (2026-2027)",
    designation: "Assistant Professor",
  });

  useEffect(() => {
    async function load() {
      try {
        const depts = await apiRequest<Department[]>("/api/departments");
        setDepartments(depts);
        if (isEdit && userId) {
          const u = await apiRequest<UserListItem>(`/api/users/${userId}`);
          setForm((prev) => ({
            ...prev,
            full_name: u.full_name,
            username: u.username,
            email: u.email,
            role: u.role,
            department_id: u.department_id ?? "",
          }));
        } else if (depts.length > 0) {
          setForm((prev) => ({ ...prev, department_id: depts[0].id }));
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to load user details.");
      }
    }
    void load();
  }, [isEdit, userId]);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    const deptId = form.department_id === "" ? null : Number(form.department_id);
    try {
      if (isEdit && userId) {
        await apiRequest(`/api/users/${userId}`, {
          method: "PUT",
          body: JSON.stringify({
            full_name: form.full_name,
            email: form.email,
            role: form.role,
            department_id: deptId,
          }),
        });
      } else {
        await apiRequest("/api/users", {
          method: "POST",
          body: JSON.stringify({ ...form, department_id: deptId }),
        });
      }
      router.push("/users");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to save user.");
    } finally {
      setSaving(false);
    }
  }

  async function handlePasswordReset(e: React.FormEvent) {
    e.preventDefault();
    if (!userId) return;
    setResetting(true);
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/users/${userId}/reset-password`, {
        method: "POST",
        body: JSON.stringify({ new_password: newPassword }),
      });
      setNewPassword("");
      setSuccessMsg("Password reset completed and active sessions revoked.");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to reset password.");
    } finally {
      setResetting(false);
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}

      <section className="card">
        <div className="card-header">
          <div>
            <h3>{isEdit ? "Edit User Account" : "Create New User Account"}</h3>
            <p className="card-subtitle">All accounts are persisted in SQL Server with PBKDF2-SHA256 hashed credentials.</p>
          </div>
        </div>
        <form onSubmit={handleSubmit}>
          <div className="erp-form-grid">
            <label className="erp-field"><span className="erp-field-label">Full Name *</span><input className="erp-input" value={form.full_name} onChange={(e) => setForm({ ...form, full_name: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Username *</span><input className="erp-input" value={form.username} onChange={(e) => setForm({ ...form, username: e.target.value })} disabled={isEdit} required /></label>
            <label className="erp-field"><span className="erp-field-label">Institutional Email *</span><input type="email" className="erp-input" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required /></label>
            <label className="erp-field">
              <span className="erp-field-label">Role *</span>
              <select className="erp-select" value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as UserRole })} required>
                <option value="student">Student</option>
                <option value="professor">Professor</option>
                <option value="hod">HOD</option>
              </select>
            </label>
            <label className="erp-field">
              <span className="erp-field-label">Department</span>
              <select className="erp-select" value={form.department_id} onChange={(e) => setForm({ ...form, department_id: e.target.value })}>
                <option value="">Unassigned</option>
                {departments.map((d) => (
                  <option key={d.id} value={d.id}>{d.code} — {d.name}</option>
                ))}
              </select>
            </label>
            {!isEdit && (
              <>
                <label className="erp-field"><span className="erp-field-label">Initial Password (min 8 chars) *</span><input type="password" className="erp-input" minLength={8} value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} required /></label>
                {form.role === "student" && (
                  <>
                    <label className="erp-field"><span className="erp-field-label">Academic Program</span><input className="erp-input" value={form.program} onChange={(e) => setForm({ ...form, program: e.target.value })} /></label>
                    <label className="erp-field"><span className="erp-field-label">Academic Year</span><input className="erp-input" value={form.academic_year} onChange={(e) => setForm({ ...form, academic_year: e.target.value })} /></label>
                  </>
                )}
                {form.role === "professor" && (
                  <label className="erp-field"><span className="erp-field-label">Designation</span><input className="erp-input" value={form.designation} onChange={(e) => setForm({ ...form, designation: e.target.value })} /></label>
                )}
              </>
            )}
          </div>
          <div className="erp-form-actions">
            <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : isEdit ? "Save Changes" : "Create Account"}</button>
            <Link className="btn" href="/users">Cancel</Link>
          </div>
        </form>
      </section>

      {isEdit && (
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Reset User Password</h3>
              <p className="card-subtitle">Revokes existing active sessions and sets a newly hashed password.</p>
            </div>
          </div>
          <form className="erp-form-grid" onSubmit={handlePasswordReset}>
            <label className="erp-field">
              <span className="erp-field-label">New Password (min 8 characters)</span>
              <input type="password" className="erp-input" minLength={8} value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
            </label>
            <div className="erp-field" style={{ justifyContent: "flex-end" }}>
              <button type="submit" className="btn btn-danger" disabled={resetting}>{resetting ? "Resetting..." : "Reset Password"}</button>
            </div>
          </form>
        </section>
      )}
    </div>
  );
}
