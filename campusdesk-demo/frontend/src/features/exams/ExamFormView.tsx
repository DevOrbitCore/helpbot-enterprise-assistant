"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import type { CourseItem, ExamItem, UserListItem } from "@/types/erp";

interface QuestionDraft {
  question_type: "mcq" | "true_false" | "short_answer";
  prompt: string;
  optionsText: string;
  correct_answer: string;
  marks: number;
}

export function ExamFormView({ examId }: { examId?: number }) {
  const router = useRouter();
  const isEdit = Boolean(examId);

  const [courses, setCourses] = useState<CourseItem[]>([]);
  const [students, setStudents] = useState<UserListItem[]>([]);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const nowLocal = new Date().toISOString().slice(0, 16);
  const nextWeekLocal = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 16);

  const [form, setForm] = useState({
    course_id: "" as string | number,
    title: "",
    description: "",
    instructions: "",
    duration_minutes: 30,
    start_at: nowLocal,
    end_at: nextWeekLocal,
    is_published: true,
    assigned_student_ids: [] as number[],
    questions: [{ question_type: "mcq", prompt: "", optionsText: "", correct_answer: "", marks: 5 }] as QuestionDraft[],
  });

  useEffect(() => {
    async function load() {
      try {
        const [courseList, studentList] = await Promise.all([
          apiRequest<CourseItem[]>("/api/courses"),
          apiRequest<UserListItem[]>("/api/users?role=student"),
        ]);
        setCourses(courseList);
        setStudents(studentList);
        if (!isEdit && courseList.length > 0) {
          setForm((prev) => ({ ...prev, course_id: courseList[0].id }));
        }
        if (isEdit && examId) {
          const e = await apiRequest<ExamItem>(`/api/exams/${examId}`);
          setForm({
            course_id: e.course_id,
            title: e.title,
            description: e.description,
            instructions: e.instructions,
            duration_minutes: e.duration_minutes,
            start_at: (e.start_at || "").slice(0, 16),
            end_at: (e.end_at || "").slice(0, 16),
            is_published: Boolean(e.is_published),
            assigned_student_ids: e.assigned_student_ids || [],
            questions: (e.questions || []).map((q) => ({
              question_type: q.question_type,
              prompt: q.prompt,
              optionsText: (q.options || []).join(", "),
              correct_answer: q.correct_answer || "",
              marks: q.marks,
            })),
          });
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Could not load exam form.");
      }
    }
    void load();
  }, [examId, isEdit]);

  function toggleStudent(sid: number) {
    setForm((prev) => ({
      ...prev,
      assigned_student_ids: prev.assigned_student_ids.includes(sid)
        ? prev.assigned_student_ids.filter((id) => id !== sid)
        : [...prev.assigned_student_ids, sid],
    }));
  }

  function updateQuestion(idx: number, patch: Partial<QuestionDraft>) {
    setForm((prev) => {
      const next = [...prev.questions];
      next[idx] = { ...next[idx], ...patch };
      return { ...prev, questions: next };
    });
  }

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    const formattedQuestions = form.questions.map((q) => ({
      question_type: q.question_type,
      prompt: q.prompt,
      options:
        q.question_type === "mcq"
          ? q.optionsText.split(",").map((o) => o.trim()).filter(Boolean)
          : q.question_type === "true_false"
          ? ["True", "False"]
          : [],
      correct_answer: q.question_type === "short_answer" ? "" : q.correct_answer,
      marks: Number(q.marks),
    }));

    const body = {
      course_id: Number(form.course_id),
      title: form.title,
      description: form.description,
      instructions: form.instructions,
      duration_minutes: Number(form.duration_minutes),
      start_at: form.start_at,
      end_at: form.end_at,
      is_published: form.is_published,
      assigned_student_ids: form.assigned_student_ids,
      questions: formattedQuestions,
    };

    try {
      if (isEdit && examId) {
        await apiRequest(`/api/exams/${examId}`, { method: "PUT", body: JSON.stringify(body) });
      } else {
        await apiRequest("/api/exams", { method: "POST", body: JSON.stringify(body) });
      }
      router.push("/exams");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to save examination.");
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
            <h3>{isEdit ? "Edit Online Examination" : "Create Online Examination"}</h3>
            <p className="card-subtitle">Configure exam schedule, assign students, and build MCQ, True/False, or Short-Answer questions.</p>
          </div>
        </div>
        <form onSubmit={handleSave}>
          <div className="erp-form-grid">
            {!isEdit && (
              <label className="erp-field">
                <span className="erp-field-label">Course *</span>
                <select className="erp-select" value={form.course_id} onChange={(e) => setForm({ ...form, course_id: Number(e.target.value) })} required>
                  {courses.map((c) => <option key={c.id} value={c.id}>{c.code} — {c.name}</option>)}
                </select>
              </label>
            )}
            <label className="erp-field"><span className="erp-field-label">Examination Title *</span><input className="erp-input" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Duration (Minutes) *</span><input type="number" min={5} max={300} className="erp-input" value={form.duration_minutes} onChange={(e) => setForm({ ...form, duration_minutes: Number(e.target.value) })} required /></label>
            <label className="erp-field">
              <span className="erp-field-label">Publication Status</span>
              <select className="erp-select" value={String(form.is_published)} onChange={(e) => setForm({ ...form, is_published: e.target.value === "true" })}>
                <option value="true">Published (Visible to Assigned Students)</option>
                <option value="false">Draft (Hidden)</option>
              </select>
            </label>
            <label className="erp-field"><span className="erp-field-label">Start Date &amp; Time *</span><input type="datetime-local" className="erp-input" value={form.start_at} onChange={(e) => setForm({ ...form, start_at: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">End Date &amp; Time *</span><input type="datetime-local" className="erp-input" value={form.end_at} onChange={(e) => setForm({ ...form, end_at: e.target.value })} required /></label>
            <label className="erp-field full-span"><span className="erp-field-label">Description</span><textarea className="erp-textarea" value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></label>
            <label className="erp-field full-span"><span className="erp-field-label">Instructions</span><textarea className="erp-textarea" value={form.instructions} onChange={(e) => setForm({ ...form, instructions: e.target.value })} /></label>
            <div className="erp-field full-span">
              <span className="erp-field-label">Assign Students (leave unchecked to auto-assign enrolled course students)</span>
              <div className="toolbar">
                {students.map((s) => (
                  <label key={s.id} style={{ display: "inline-flex", alignItems: "center", gap: 5, fontSize: 13 }}>
                    <input type="checkbox" checked={form.assigned_student_ids.includes(s.id)} onChange={() => toggleStudent(s.id)} />
                    {s.full_name}
                  </label>
                ))}
              </div>
            </div>
          </div>

          <div className="card-header" style={{ marginTop: 20 }}>
            <h3>Examination Questions ({form.questions.length})</h3>
            <button type="button" className="btn btn-sm" onClick={() => setForm({ ...form, questions: [...form.questions, { question_type: "mcq", prompt: "", optionsText: "", correct_answer: "", marks: 5 }] })}>
              Add Question
            </button>
          </div>

          {form.questions.map((q, idx) => (
            <div key={idx} className="card" style={{ background: "var(--erp-surface-subtle)", marginBottom: 12 }}>
              <div className="card-header" style={{ marginBottom: 10 }}>
                <strong>Question {idx + 1}</strong>
                {form.questions.length > 1 && (
                  <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => setForm({ ...form, questions: form.questions.filter((_, i) => i !== idx) })}>Remove</button>
                )}
              </div>
              <div className="erp-form-grid">
                <label className="erp-field">
                  <span className="erp-field-label">Question Type</span>
                  <select className="erp-select" value={q.question_type} onChange={(e) => updateQuestion(idx, { question_type: e.target.value as QuestionDraft["question_type"] })}>
                    <option value="mcq">Multiple Choice (MCQ)</option>
                    <option value="true_false">True / False</option>
                    <option value="short_answer">Short Answer</option>
                  </select>
                </label>
                <label className="erp-field"><span className="erp-field-label">Marks *</span><input type="number" min={1} step={0.5} className="erp-input" value={q.marks} onChange={(e) => updateQuestion(idx, { marks: Number(e.target.value) })} required /></label>
                <label className="erp-field full-span"><span className="erp-field-label">Question Prompt *</span><textarea className="erp-textarea" style={{ minHeight: 60 }} value={q.prompt} onChange={(e) => updateQuestion(idx, { prompt: e.target.value })} required /></label>
                {q.question_type === "mcq" && (
                  <label className="erp-field"><span className="erp-field-label">Options (comma-separated) *</span><input className="erp-input" value={q.optionsText} onChange={(e) => updateQuestion(idx, { optionsText: e.target.value })} required /></label>
                )}
                {q.question_type !== "short_answer" && (
                  <label className="erp-field"><span className="erp-field-label">Correct Answer *</span><input className="erp-input" value={q.correct_answer} onChange={(e) => updateQuestion(idx, { correct_answer: e.target.value })} required /></label>
                )}
              </div>
            </div>
          ))}

          <div className="erp-form-actions">
            <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : isEdit ? "Save Examination" : "Create Examination"}</button>
            <Link className="btn" href="/exams">Cancel</Link>
          </div>
        </form>
      </section>
    </div>
  );
}
