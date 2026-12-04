"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { CourseActivityItem, CourseItem } from "@/types/erp";

export function CourseDetailView({ courseId }: { courseId: number }) {
  const { user } = useAuth();
  const role = user?.role || "student";
  const canManage = role === "hod" || role === "professor";

  const [course, setCourse] = useState<CourseItem | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  const [showNewActivity, setShowNewActivity] = useState(false);

  const [studentAnswers, setStudentAnswers] = useState<Record<number, string[]>>({});
  const [gradeDrafts, setGradeDrafts] = useState<Record<number, { marks_awarded: number; feedback: string }>>({});
  const [newAct, setNewAct] = useState({
    title: "",
    instructions: "",
    questionsText: "",
    max_marks: 10,
    deadline: "",
    is_published: true,
  });

  const loadCourse = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const data = await apiRequest<CourseItem>(`/api/courses/${courseId}`);
      setCourse(data);
      const ansMap: Record<number, string[]> = {};
      const gMap: Record<number, { marks_awarded: number; feedback: string }> = {};
      for (const act of data.activities || []) {
        const existing = act.my_submission?.answers || [];
        ansMap[act.id] = act.questions.map((_, i) => existing[i] || "");
        for (const sub of act.submissions || []) {
          gMap[sub.id] = { marks_awarded: sub.marks_awarded ?? 0, feedback: sub.feedback || "" };
        }
      }
      setStudentAnswers(ansMap);
      setGradeDrafts(gMap);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load course.");
    } finally {
      setLoading(false);
    }
  }, [courseId]);

  useEffect(() => {
    void loadCourse();
  }, [loadCourse]);

  async function registerNow() {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/courses/${courseId}/register`, { method: "POST" });
      setSuccessMsg("Registered for course.");
      await loadCourse();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Registration failed.");
    }
  }

  async function createActivity(e: React.FormEvent) {
    e.preventDefault();
    setError("");
    setSuccessMsg("");
    const questions = newAct.questionsText.split("\n").map((s) => s.trim()).filter(Boolean);
    try {
      await apiRequest(`/api/courses/${courseId}/activities`, {
        method: "POST",
        body: JSON.stringify({
          title: newAct.title,
          instructions: newAct.instructions,
          questions,
          max_marks: Number(newAct.max_marks),
          deadline: newAct.deadline,
          is_published: newAct.is_published,
        }),
      });
      setNewAct({ title: "", instructions: "", questionsText: "", max_marks: 10, deadline: "", is_published: true });
      setShowNewActivity(false);
      setSuccessMsg("Activity created successfully.");
      await loadCourse();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not create activity.");
    }
  }

  async function submitStudentActivity(act: CourseActivityItem) {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/courses/activities/${act.id}/submit`, {
        method: "POST",
        body: JSON.stringify({ answers: studentAnswers[act.id] || [] }),
      });
      setSuccessMsg(`Submitted answers for "${act.title}".`);
      await loadCourse();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Submission failed.");
    }
  }

  async function gradeSub(subId: number) {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/courses/submissions/${subId}/grade`, {
        method: "POST",
        body: JSON.stringify(gradeDrafts[subId]),
      });
      setSuccessMsg("Grade and feedback saved.");
      await loadCourse();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not save grade.");
    }
  }

  if (loading) return <div className="card"><p className="muted">Loading course workspace...</p></div>;

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      {course && (
        <>
          <section className="card">
            <div className="card-header">
              <div>
                <h3><span className="erp-code-pill">{course.code}</span> {course.name}</h3>
                <p className="card-subtitle">Professor: {course.professor_name} · {course.department_name || "General"} · {course.duration}</p>
              </div>
              <div className="toolbar">
                <Link className="btn btn-sm" href="/courses">Back to Courses</Link>
                {role === "student" && !course.is_registered && (
                  <button type="button" className="btn btn-sm btn-primary" onClick={registerNow}>Register for Course</button>
                )}
                {canManage && (
                  <button type="button" className="btn btn-sm btn-primary" onClick={() => setShowNewActivity(!showNewActivity)}>
                    {showNewActivity ? "Close Activity Form" : "Add Q&A Activity"}
                  </button>
                )}
              </div>
            </div>
            <p style={{ margin: "0 0 12px" }}>{course.description || "No description provided."}</p>
            {course.learning_material && (
              <div className="notice-box" style={{ whiteSpace: "pre-wrap" }}>
                <strong>Learning Material:</strong><br />{course.learning_material}
              </div>
            )}
            {role === "student" && course.is_registered && (
              <div style={{ maxWidth: 320 }}>
                <div style={{ fontSize: 12, fontWeight: 600, marginBottom: 4 }}>
                  Course Progress: {course.registration?.progress_percent || 0}% ({course.registration?.status})
                </div>
                <div className="progress-track">
                  <div className="progress-fill" style={{ width: `${course.registration?.progress_percent || 0}%` }} />
                </div>
              </div>
            )}
          </section>

          {canManage && showNewActivity && (
            <section className="card">
              <div className="card-header"><h3>Create Question-and-Answer Activity</h3></div>
              <form onSubmit={createActivity}>
                <div className="erp-form-grid">
                  <label className="erp-field"><span className="erp-field-label">Activity Title *</span><input className="erp-input" value={newAct.title} onChange={(e) => setNewAct({ ...newAct, title: e.target.value })} required /></label>
                  <label className="erp-field"><span className="erp-field-label">Maximum Marks *</span><input type="number" min={1} step={0.5} className="erp-input" value={newAct.max_marks} onChange={(e) => setNewAct({ ...newAct, max_marks: Number(e.target.value) })} required /></label>
                  <label className="erp-field"><span className="erp-field-label">Deadline</span><input type="date" className="erp-input" value={newAct.deadline} onChange={(e) => setNewAct({ ...newAct, deadline: e.target.value })} /></label>
                  <label className="erp-field">
                    <span className="erp-field-label">Publish Immediately</span>
                    <select className="erp-select" value={String(newAct.is_published)} onChange={(e) => setNewAct({ ...newAct, is_published: e.target.value === "true" })}>
                      <option value="true">Published</option>
                      <option value="false">Draft</option>
                    </select>
                  </label>
                  <label className="erp-field full-span"><span className="erp-field-label">Instructions</span><textarea className="erp-textarea" value={newAct.instructions} onChange={(e) => setNewAct({ ...newAct, instructions: e.target.value })} /></label>
                  <label className="erp-field full-span"><span className="erp-field-label">Questions (one per line) *</span><textarea className="erp-textarea" value={newAct.questionsText} onChange={(e) => setNewAct({ ...newAct, questionsText: e.target.value })} required /></label>
                </div>
                <div className="erp-form-actions">
                  <button type="submit" className="btn btn-primary">Publish Activity</button>
                  <button type="button" className="btn" onClick={() => setShowNewActivity(false)}>Cancel</button>
                </div>
              </form>
            </section>
          )}

          <section className="card">
            <div className="card-header"><h3>Course Q&amp;A Activities</h3></div>
            {!course.activities?.length ? (
              <div className="empty-state">No activities created for this course yet.</div>
            ) : (
              course.activities.map((act) => (
                <div key={act.id} className="card" style={{ marginBottom: 14, background: "var(--erp-surface-subtle)" }}>
                  <div className="card-header" style={{ marginBottom: 10 }}>
                    <div>
                      <h3>{act.title}</h3>
                      <p className="card-subtitle">Max Marks: {act.max_marks} · Deadline: {act.deadline || "Open"}</p>
                    </div>
                    <span className={`erp-badge ${act.is_published ? "erp-badge-success" : "erp-badge-neutral"}`}>
                      {act.is_published ? "Published" : "Draft"}
                    </span>
                  </div>
                  {act.instructions && <p className="muted" style={{ margin: "0 0 10px" }}>{act.instructions}</p>}

                  {role === "student" ? (
                    !course.is_registered ? (
                      <div className="muted">Register for this course to submit answers.</div>
                    ) : (
                      <div>
                        {act.questions.map((q, idx) => (
                          <div key={idx} className="erp-field" style={{ marginBottom: 10 }}>
                            <span className="erp-field-label">Q{idx + 1}. {q}</span>
                            <textarea
                              className="erp-textarea"
                              style={{ minHeight: 64 }}
                              value={(studentAnswers[act.id] || [])[idx] || ""}
                              onChange={(e) => {
                                const next = [...(studentAnswers[act.id] || [])];
                                next[idx] = e.target.value;
                                setStudentAnswers({ ...studentAnswers, [act.id]: next });
                              }}
                              placeholder="Write your answer..."
                            />
                          </div>
                        ))}
                        <div className="toolbar">
                          <button type="button" className="btn btn-sm btn-primary" onClick={() => submitStudentActivity(act)}>
                            {act.my_submission ? "Update Submission" : "Submit Answers"}
                          </button>
                          {act.my_submission && (
                            <span className="erp-badge erp-badge-info">
                              {act.my_submission.status}
                              {act.my_submission.marks_awarded !== null && ` · Score: ${act.my_submission.marks_awarded} / ${act.max_marks}`}
                            </span>
                          )}
                        </div>
                        {act.my_submission?.feedback && (
                          <p className="notice-box success" style={{ marginTop: 10 }}>
                            <strong>Professor Feedback:</strong> {act.my_submission.feedback}
                          </p>
                        )}
                      </div>
                    )
                  ) : (
                    <>
                      <ol style={{ margin: "0 0 12px", paddingLeft: 18, fontSize: 13 }}>
                        {act.questions.map((q, idx) => <li key={idx}>{q}</li>)}
                      </ol>
                      {!act.submissions?.length ? (
                        <div className="muted">No student submissions yet.</div>
                      ) : (
                        <div className="table-wrap">
                          <table className="data-table">
                            <thead><tr><th>Student</th><th>Answers</th><th>Status</th><th>Marks &amp; Feedback</th><th className="col-action">Grade</th></tr></thead>
                            <tbody>
                              {act.submissions.map((sub) => (
                                <tr key={sub.id}>
                                  <td className="cell-primary">{sub.student_name}</td>
                                  <td>
                                    {sub.answers.map((ans, i) => (
                                      <div key={i} style={{ fontSize: 12, marginBottom: 4 }}><strong>A{i + 1}:</strong> {ans}</div>
                                    ))}
                                  </td>
                                  <td><span className={`erp-badge ${sub.status === "Graded" ? "erp-badge-success" : "erp-badge-warning"}`}>{sub.status}</span></td>
                                  <td>
                                    <div className="toolbar">
                                      <input
                                        type="number"
                                        min={0}
                                        max={act.max_marks}
                                        step={0.5}
                                        className="erp-input"
                                        style={{ width: 78 }}
                                        value={gradeDrafts[sub.id]?.marks_awarded ?? 0}
                                        onChange={(e) => setGradeDrafts({ ...gradeDrafts, [sub.id]: { ...gradeDrafts[sub.id], marks_awarded: Number(e.target.value) } })}
                                      />
                                      <input
                                        className="erp-input"
                                        style={{ width: 170 }}
                                        placeholder="Feedback"
                                        value={gradeDrafts[sub.id]?.feedback ?? ""}
                                        onChange={(e) => setGradeDrafts({ ...gradeDrafts, [sub.id]: { ...gradeDrafts[sub.id], feedback: e.target.value } })}
                                      />
                                    </div>
                                  </td>
                                  <td className="col-action">
                                    <button type="button" className="btn btn-sm btn-primary" onClick={() => gradeSub(sub.id)}>Save Grade</button>
                                  </td>
                                </tr>
                              ))}
                            </tbody>
                          </table>
                        </div>
                      )}
                    </>
                  )}
                </div>
              ))
            )}
          </section>
        </>
      )}
    </div>
  );
}
