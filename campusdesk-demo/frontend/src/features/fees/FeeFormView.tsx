"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import type { FeesDashboardResponse, UserListItem } from "@/types/erp";

export function FeeFormView({ feeId }: { feeId?: number }) {
  const router = useRouter();
  const isEdit = Boolean(feeId);

  const [students, setStudents] = useState<UserListItem[]>([]);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [form, setForm] = useState({
    student_id: "" as string | number,
    title: "",
    description: "",
    amount: 100,
    due_date: "",
  });

  useEffect(() => {
    async function load() {
      try {
        if (!isEdit) {
          const stus = await apiRequest<UserListItem[]>("/api/users?role=student");
          setStudents(stus);
          if (stus.length > 0) setForm((prev) => ({ ...prev, student_id: stus[0].id }));
        } else if (feeId) {
          const res = await apiRequest<FeesDashboardResponse>("/api/fees");
          const found = res.fees.find((f) => f.id === feeId);
          if (found) {
            setForm({
              student_id: found.student_id,
              title: found.title,
              description: found.description,
              amount: found.amount,
              due_date: found.due_date,
            });
          }
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Could not load fee form.");
      }
    }
    void load();
  }, [feeId, isEdit]);

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    try {
      if (isEdit && feeId) {
        await apiRequest(`/api/fees/${feeId}`, {
          method: "PUT",
          body: JSON.stringify({
            title: form.title,
            description: form.description,
            amount: Number(form.amount),
            due_date: form.due_date,
          }),
        });
      } else {
        await apiRequest("/api/fees", {
          method: "POST",
          body: JSON.stringify({
            ...form,
            student_id: Number(form.student_id),
            amount: Number(form.amount),
          }),
        });
      }
      router.push("/fees");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unable to save fee assignment.");
    } finally {
      setSaving(false);
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>{isEdit ? "Edit Fee Assignment" : "Assign Fee to Student"}</h3>
            <p className="card-subtitle">Assigned fees immediately appear on the selected student&apos;s Fee Dashboard.</p>
          </div>
        </div>
        <form onSubmit={handleSave}>
          <div className="erp-form-grid">
            {!isEdit && (
              <label className="erp-field">
                <span className="erp-field-label">Select Student *</span>
                <select className="erp-select" value={form.student_id} onChange={(e) => setForm({ ...form, student_id: Number(e.target.value) })} required>
                  {students.map((s) => (
                    <option key={s.id} value={s.id}>{s.full_name} ({s.member_code || s.username})</option>
                  ))}
                </select>
              </label>
            )}
            <label className="erp-field"><span className="erp-field-label">Fee Title *</span><input className="erp-input" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Amount (USD) *</span><input type="number" min={1} step={0.01} className="erp-input" value={form.amount} onChange={(e) => setForm({ ...form, amount: Number(e.target.value) })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Due Date *</span><input type="date" className="erp-input" value={form.due_date} onChange={(e) => setForm({ ...form, due_date: e.target.value })} required /></label>
            <label className="erp-field full-span"><span className="erp-field-label">Description</span><textarea className="erp-textarea" value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></label>
          </div>
          <div className="erp-form-actions">
            <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : isEdit ? "Update Fee" : "Assign Fee"}</button>
            <Link className="btn" href="/fees">Cancel</Link>
          </div>
        </form>
      </section>
    </div>
  );
}
