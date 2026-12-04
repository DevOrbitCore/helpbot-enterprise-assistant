"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { ExamItem } from "@/types/erp";

export function ExamsView() {
  const { user } = useAuth();
  const role = user?.role || "student";
  const canManage = role === "hod" || role === "professor";

  const [exams, setExams] = useState<ExamItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const loadExams = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      setExams(await apiRequest<ExamItem[]>("/api/exams"));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load examinations.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadExams();
  }, [loadExams]);

  async function deleteExam(exam: ExamItem) {
    if (!window.confirm(`Delete examination "${exam.title}"?`)) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/exams/${exam.id}`, { method: "DELETE" });
      setSuccessMsg(`Deleted "${exam.title}".`);
      await loadExams();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not delete examination.");
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>{role === "student" ? "My Online Examinations" : "Online Examination Management"}</h3>
            <p className="card-subtitle">
              {role === "student"
                ? "Start eligible exams, submit answers, and view released results."
                : "Create, publish, evaluate short-answer responses, and release student results."}
            </p>
          </div>
          {canManage && <Link className="btn btn-primary" href="/exams/new">Create Examination</Link>}
        </div>

        {loading ? (
          <div className="empty-state">Loading examinations...</div>
        ) : exams.length === 0 ? (
          <div className="empty-state">No examinations found.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Examination</th>
                  <th>Course</th>
                  <th>Duration</th>
                  <th>Availability Window</th>
                  {role === "student" ? <th>Status / Score</th> : <th>Published / Attempts</th>}
                  <th className="col-action">Actions</th>
                </tr>
              </thead>
              <tbody>
                {exams.map((e) => (
                  <tr key={e.id}>
                    <td>
                      <div className="cell-primary">{e.title}</div>
                      <div className="muted" style={{ fontSize: 12 }}>{e.question_count} questions · {e.professor_name}</div>
                    </td>
                    <td><span className="erp-code-pill">{e.course_code}</span></td>
                    <td className="cell-nowrap">{e.duration_minutes} min</td>
                    <td className="cell-nowrap" style={{ fontSize: 12 }}>
                      <div>{(e.start_at || "").slice(0, 16).replace("T", " ")}</div>
                      <div className="muted">to {(e.end_at || "").slice(0, 16).replace("T", " ")}</div>
                    </td>
                    {role === "student" ? (
                      <td>
                        {!e.attempt_status ? (
                          <span className="erp-badge erp-badge-info">Not Started</span>
                        ) : e.attempt_status === "InProgress" ? (
                          <span className="erp-badge erp-badge-warning">In Progress</span>
                        ) : e.results_published ? (
                          <span className="erp-badge erp-badge-success">Score: {e.total_score} / {e.max_score}</span>
                        ) : (
                          <span className="erp-badge erp-badge-neutral">Submitted (Pending Release)</span>
                        )}
                      </td>
                    ) : (
                      <td>
                        <span className={`erp-badge ${e.is_published ? "erp-badge-success" : "erp-badge-neutral"}`}>
                          {e.is_published ? "Published" : "Draft"}
                        </span>
                        <span className="muted" style={{ marginLeft: 6, fontSize: 12 }}>{e.attempt_count} attempts</span>
                      </td>
                    )}
                    <td className="col-action">
                      <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                        {role === "student" ? (
                          <Link
                            className={`btn btn-sm ${!e.attempt_status || e.attempt_status === "InProgress" ? "btn-primary" : ""}`}
                            href={`/exams/${e.id}/attempt`}
                          >
                            {!e.attempt_status ? "Start Exam" : e.attempt_status === "InProgress" ? "Resume" : "View"}
                          </Link>
                        ) : (
                          <>
                            <Link className="btn btn-sm btn-primary" href={`/exams/${e.id}/evaluate`}>Evaluate</Link>
                            <Link className="btn btn-sm" href={`/exams/${e.id}/edit`}>Edit</Link>
                            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => deleteExam(e)}>Delete</button>
                          </>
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
