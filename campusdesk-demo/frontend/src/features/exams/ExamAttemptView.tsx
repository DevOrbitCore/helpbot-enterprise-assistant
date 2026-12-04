"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { ExamItem } from "@/types/erp";

export function ExamAttemptView({ examId }: { examId: number }) {
  const { refreshNotifications } = useAuth();
  const [exam, setExam] = useState<ExamItem | null>(null);
  const [loading, setLoading] = useState(true);
  const [starting, setStarting] = useState(false);
  const [saving, setSaving] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  const [activeIndex, setActiveIndex] = useState(0);
  const [answers, setAnswers] = useState<Record<string, string>>({});

  const loadExam = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const data = await apiRequest<ExamItem>(`/api/exams/${examId}`);
      setExam(data);
      const ansMap: Record<string, string> = {};
      for (const q of data.questions || []) {
        const saved = (data.my_attempt?.answers || []).find((a) => a.question_id === q.id);
        ansMap[String(q.id)] = saved ? saved.answer_text : "";
      }
      setAnswers(ansMap);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load examination.");
    } finally {
      setLoading(false);
    }
  }, [examId]);

  useEffect(() => {
    void loadExam();
  }, [loadExam]);

  async function startAttempt() {
    setStarting(true);
    setError("");
    try {
      await apiRequest(`/api/exams/${examId}/start`, { method: "POST" });
      await loadExam();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not start examination.");
    } finally {
      setStarting(false);
    }
  }

  async function saveProgress() {
    setSaving(true);
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/exams/${examId}/save-progress`, {
        method: "PUT",
        body: JSON.stringify({ answers }),
      });
      setSuccessMsg("Examination progress saved.");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not save progress.");
    } finally {
      setSaving(false);
    }
  }

  async function submitExam() {
    if (!window.confirm("Submit your final examination? You will not be able to modify answers afterward.")) return;
    setSubmitting(true);
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/exams/${examId}/submit`, {
        method: "POST",
        body: JSON.stringify({ answers }),
      });
      setSuccessMsg("Examination submitted successfully.");
      await loadExam();
      await refreshNotifications();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Submission failed.");
    } finally {
      setSubmitting(false);
    }
  }

  if (loading) return <div className="card"><p className="muted">Loading examination session...</p></div>;

  const questions = exam?.questions || [];
  const currentQuestion = questions[activeIndex] || null;

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      {exam && (
        <section className="card">
          <div className="card-header">
            <div>
              <h3><span className="erp-code-pill">{exam.course_code}</span> {exam.title}</h3>
              <p className="card-subtitle">Duration: {exam.duration_minutes} min · {questions.length} Questions</p>
            </div>
            <Link className="btn btn-sm" href="/exams">Back to Exams</Link>
          </div>
          {exam.instructions && <p className="notice-box">{exam.instructions}</p>}

          {!exam.my_attempt ? (
            <button type="button" className="btn btn-primary" disabled={starting} onClick={startAttempt}>
              {starting ? "Starting..." : "Start Examination Attempt"}
            </button>
          ) : exam.my_attempt.status !== "InProgress" ? (
            <div>
              <div className="notice-box success">
                <strong>Attempt Submitted:</strong> Status is <strong>{exam.my_attempt.status}</strong>.{" "}
                {exam.results_published
                  ? `Final Score: ${exam.my_attempt.total_score} / ${exam.my_attempt.max_score}.`
                  : "Results will appear here once released by your professor."}
              </div>
              {exam.results_published && (
                <div className="table-wrap">
                  <table className="data-table">
                    <thead><tr><th>Question</th><th>Your Answer</th><th className="col-numeric">Marks</th><th>Feedback</th></tr></thead>
                    <tbody>
                      {questions.map((q) => {
                        const ans = (exam.my_attempt?.answers || []).find((a) => a.question_id === q.id);
                        return (
                          <tr key={q.id}>
                            <td>{q.prompt}</td>
                            <td>{ans?.answer_text || "—"}</td>
                            <td className="col-numeric">{ans?.marks_awarded ?? 0} / {q.marks}</td>
                            <td>{ans?.feedback || "—"}</td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          ) : (
            <div>
              <div className="toolbar" style={{ marginBottom: 16 }}>
                {questions.map((q, idx) => (
                  <button
                    key={q.id}
                    type="button"
                    className={`btn btn-sm ${idx === activeIndex ? "btn-primary" : ""}`}
                    onClick={() => setActiveIndex(idx)}
                  >
                    Q{idx + 1} {answers[String(q.id)] ? "✓" : ""}
                  </button>
                ))}
              </div>
              {currentQuestion && (
                <div className="card" style={{ background: "var(--erp-surface-subtle)" }}>
                  <div className="card-header">
                    <strong>Question {activeIndex + 1} of {questions.length}</strong>
                    <span className="erp-badge erp-badge-info">{currentQuestion.marks} Marks</span>
                  </div>
                  <p style={{ fontSize: 15, fontWeight: 500, margin: "0 0 14px" }}>{currentQuestion.prompt}</p>
                  {currentQuestion.question_type === "mcq" || currentQuestion.question_type === "true_false" ? (
                    <div>
                      {currentQuestion.options.map((opt) => (
                        <label
                          key={opt}
                          style={{
                            display: "flex",
                            alignItems: "center",
                            gap: 8,
                            padding: "8px 10px",
                            background: "#fff",
                            border: "1px solid var(--erp-border)",
                            borderRadius: 6,
                            marginBottom: 8,
                            cursor: "pointer",
                          }}
                        >
                          <input
                            type="radio"
                            name={`q-${currentQuestion.id}`}
                            value={opt}
                            checked={answers[String(currentQuestion.id)] === opt}
                            onChange={() => setAnswers({ ...answers, [String(currentQuestion.id)]: opt })}
                          />
                          <span>{opt}</span>
                        </label>
                      ))}
                    </div>
                  ) : (
                    <textarea
                      className="erp-textarea"
                      placeholder="Write your short answer here..."
                      value={answers[String(currentQuestion.id)] || ""}
                      onChange={(e) => setAnswers({ ...answers, [String(currentQuestion.id)]: e.target.value })}
                    />
                  )}
                </div>
              )}
              <div className="erp-form-actions" style={{ justifyContent: "space-between" }}>
                <div className="toolbar">
                  <button type="button" className="btn" disabled={activeIndex === 0} onClick={() => setActiveIndex(activeIndex - 1)}>Previous</button>
                  <button type="button" className="btn" disabled={activeIndex >= questions.length - 1} onClick={() => setActiveIndex(activeIndex + 1)}>Next</button>
                  <button type="button" className="btn" disabled={saving} onClick={saveProgress}>{saving ? "Saving..." : "Save Progress"}</button>
                </div>
                <button type="button" className="btn btn-primary" disabled={submitting} onClick={submitExam}>
                  {submitting ? "Submitting..." : "Submit Final Examination"}
                </button>
              </div>
            </div>
          )}
        </section>
      )}
    </div>
  );
}
