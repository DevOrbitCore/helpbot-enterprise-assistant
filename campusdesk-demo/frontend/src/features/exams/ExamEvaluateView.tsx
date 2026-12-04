"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import type { ExamItem } from "@/types/erp";

export function ExamEvaluateView({ examId }: { examId: number }) {
  const [exam, setExam] = useState<ExamItem | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  const [evalDrafts, setEvalDrafts] = useState<Record<number, Record<number, { marks_awarded: number; feedback: string }>>>({});

  const loadExam = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const data = await apiRequest<ExamItem>(`/api/exams/${examId}`);
      setExam(data);
      const drafts: Record<number, Record<number, { marks_awarded: number; feedback: string }>> = {};
      for (const att of data.attempts || []) {
        drafts[att.id] = {};
        for (const q of data.questions || []) {
          const a = (att.answers || []).find((x) => x.question_id === q.id);
          drafts[att.id][q.id] = { marks_awarded: a?.marks_awarded ?? 0, feedback: a?.feedback || "" };
        }
      }
      setEvalDrafts(drafts);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load exam attempts.");
    } finally {
      setLoading(false);
    }
  }, [examId]);

  useEffect(() => {
    void loadExam();
  }, [loadExam]);

  async function saveEvaluation(attemptId: number) {
    setError("");
    setSuccessMsg("");
    const evaluations = Object.entries(evalDrafts[attemptId] || {}).map(([qid, vals]) => ({
      question_id: Number(qid),
      marks_awarded: Number(vals.marks_awarded),
      feedback: vals.feedback || "",
    }));
    try {
      await apiRequest(`/api/exams/attempts/${attemptId}/evaluate`, {
        method: "POST",
        body: JSON.stringify({ evaluations }),
      });
      setSuccessMsg("Attempt evaluation saved.");
      await loadExam();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Evaluation failed.");
    }
  }

  async function publishResults() {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/exams/${examId}/publish-results`, { method: "POST" });
      setSuccessMsg("Examination results published to students.");
      await loadExam();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not publish results.");
    }
  }

  if (loading) return <div className="card"><p className="muted">Loading examination attempts...</p></div>;

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      {exam && (
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Evaluate: {exam.title}</h3>
              <p className="card-subtitle">
                {exam.course_code} · Results Status:{" "}
                <strong>{exam.results_published ? "Published to Students" : "Not Yet Published"}</strong>
              </p>
            </div>
            <div className="toolbar">
              <Link className="btn btn-sm" href="/exams">Back to Exams</Link>
              {!exam.results_published && (
                <button type="button" className="btn btn-sm btn-primary" onClick={publishResults}>Publish Results</button>
              )}
            </div>
          </div>

          {!exam.attempts?.length ? (
            <div className="empty-state">No student attempts recorded yet.</div>
          ) : (
            exam.attempts.map((att) => (
              <div key={att.id} className="card" style={{ background: "var(--erp-surface-subtle)", marginBottom: 14 }}>
                <div className="card-header">
                  <div>
                    <strong>{att.student_name}</strong>
                    <span className="muted" style={{ marginLeft: 8 }}>{att.student_code}</span>
                  </div>
                  <div className="toolbar">
                    <span className="erp-badge erp-badge-info">{att.status}</span>
                    <span className="erp-badge erp-badge-success">Total: {att.total_score} / {att.max_score}</span>
                  </div>
                </div>
                <div className="table-wrap">
                  <table className="data-table">
                    <thead><tr><th>Question</th><th>Type</th><th>Student Answer</th><th>Marks Awarded</th><th>Feedback</th></tr></thead>
                    <tbody>
                      {(exam.questions || []).map((q) => {
                        const ans = (att.answers || []).find((a) => a.question_id === q.id);
                        const draft = evalDrafts[att.id]?.[q.id] || { marks_awarded: 0, feedback: "" };
                        return (
                          <tr key={q.id}>
                            <td>{q.prompt}</td>
                            <td>{q.question_type}</td>
                            <td>{ans?.answer_text || "—"}</td>
                            <td>
                              <input
                                type="number"
                                min={0}
                                max={q.marks}
                                step={0.5}
                                className="erp-input"
                                style={{ width: 80, display: "inline-block" }}
                                value={draft.marks_awarded}
                                onChange={(e) =>
                                  setEvalDrafts({
                                    ...evalDrafts,
                                    [att.id]: { ...evalDrafts[att.id], [q.id]: { ...draft, marks_awarded: Number(e.target.value) } },
                                  })
                                }
                              />
                              <span className="muted" style={{ fontSize: 11.5, marginLeft: 4 }}>/ {q.marks}</span>
                            </td>
                            <td>
                              <input
                                className="erp-input"
                                placeholder="Optional feedback"
                                value={draft.feedback}
                                onChange={(e) =>
                                  setEvalDrafts({
                                    ...evalDrafts,
                                    [att.id]: { ...evalDrafts[att.id], [q.id]: { ...draft, feedback: e.target.value } },
                                  })
                                }
                              />
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
                <div className="erp-form-actions">
                  <button type="button" className="btn btn-sm btn-primary" onClick={() => saveEvaluation(att.id)}>
                    Save Attempt Evaluation
                  </button>
                </div>
              </div>
            ))
          )}
        </section>
      )}
    </div>
  );
}
