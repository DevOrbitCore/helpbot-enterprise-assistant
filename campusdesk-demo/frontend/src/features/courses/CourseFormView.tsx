"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { CourseItem, Department, UserListItem } from "@/types/erp";

export function CourseFormView({ courseId }: { courseId?: number }) {
  const router = useRouter();
  const { user } = useAuth();
  const isEdit = Boolean(courseId);

  const [departments, setDepartments] = useState<Department[]>([]);
  const [professors, setProfessors] = useState<UserListItem[]>([]);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [form, setForm] = useState({
    code: "",
    name: "",
    description: "",
    department_id: "" as string | number,
    professor_id: (user?.id ?? "") as string | number,
    academic_year: "2026-2027",
    duration: "16 Weeks",
    learning_material: "",
    status: "Published" as "Draft" | "Published" | "Archived",
  });

  useEffect(() => {
    async function load() {
      try {
        const depts = await apiRequest<Department[]>("/api/departments");
        setDepartments(depts);
        if (user?.role === "hod") {
          const profs = await apiRequest<UserListItem[]>("/api/users?role=professor");
          setProfessors(profs);
          if (!isEdit && profs.length > 0) {
            setForm((prev) => ({ ...prev, professor_id: profs[0].id }));
          }
        }
        if (isEdit && courseId) {
          const c = await apiRequest<CourseItem>(`/api/courses/${courseId}`);
          setForm({
            code: c.code,
            name: c.name,
            description: c.description,
            department_id: c.department_id ?? "",
            professor_id: c.professor_id,
            academic_year: c.academic_year,
            duration: c.duration,
            learning_material: c.learning_material,
            status: c.status,
          });
        } else if (depts.length > 0) {
          setForm((prev) => ({ ...prev, department_id: user?.department_id ?? depts[0].id }));
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to load course form.");
      }
    }
    void load();
  }, [courseId, isEdit, user?.department_id, user?.role]);

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    const payload = {
      ...form,
      department_id: form.department_id === "" ? null : Number(form.department_id),
      professor_id: form.professor_id === "" ? null : Number(form.professor_id),
    };
    try {
      if (isEdit && courseId) {
        await apiRequest(`/api/courses/${courseId}`, { method: "PUT", body: JSON.stringify(payload) });
      } else {
        await apiRequest("/api/courses", { method: "POST", body: JSON.stringify(payload) });
      }
      router.push("/courses");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not save course.");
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
            <h3>{isEdit ? "Edit Course" : "Create New Course"}</h3>
            <p className="card-subtitle">Define course details, academic term, learning material, and publication status.</p>
          </div>
        </div>
        <form onSubmit={handleSave}>
          <div className="erp-form-grid">
            <label className="erp-field"><span className="erp-field-label">Course Code *</span><input className="erp-input" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} disabled={isEdit} placeholder="e.g. CS-301" required /></label>
            <label className="erp-field"><span className="erp-field-label">Course Name *</span><input className="erp-input" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required /></label>
            <label className="erp-field">
              <span className="erp-field-label">Department</span>
              <select className="erp-select" value={form.department_id} onChange={(e) => setForm({ ...form, department_id: e.target.value })}>
                {departments.map((d) => <option key={d.id} value={d.id}>{d.code} — {d.name}</option>)}
              </select>
            </label>
            {user?.role === "hod" && (
              <label className="erp-field">
                <span className="erp-field-label">Assigned Professor</span>
                <select className="erp-select" value={form.professor_id} onChange={(e) => setForm({ ...form, professor_id: e.target.value })}>
                  {professors.map((p) => <option key={p.id} value={p.id}>{p.full_name}</option>)}
                </select>
              </label>
            )}
            <label className="erp-field"><span className="erp-field-label">Academic Year</span><input className="erp-input" value={form.academic_year} onChange={(e) => setForm({ ...form, academic_year: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Course Duration</span><input className="erp-input" value={form.duration} onChange={(e) => setForm({ ...form, duration: e.target.value })} required /></label>
            <label className="erp-field">
              <span className="erp-field-label">Course Status</span>
              <select className="erp-select" value={form.status} onChange={(e) => setForm({ ...form, status: e.target.value as "Draft" | "Published" | "Archived" })}>
                <option value="Published">Published</option>
                <option value="Draft">Draft</option>
                <option value="Archived">Archived</option>
              </select>
            </label>
            <label className="erp-field full-span"><span className="erp-field-label">Course Description</span><textarea className="erp-textarea" value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></label>
            <label className="erp-field full-span"><span className="erp-field-label">Learning Material / Syllabus Notes</span><textarea className="erp-textarea" value={form.learning_material} onChange={(e) => setForm({ ...form, learning_material: e.target.value })} /></label>
          </div>
          <div className="erp-form-actions">
            <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : isEdit ? "Update Course" : "Create Course"}</button>
            <Link className="btn" href="/courses">Cancel</Link>
          </div>
        </form>
      </section>
    </div>
  );
}
