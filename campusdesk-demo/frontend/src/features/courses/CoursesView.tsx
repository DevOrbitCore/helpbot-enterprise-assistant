"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { CourseItem } from "@/types/erp";

export function CoursesView() {
  const { user } = useAuth();
  const role = user?.role || "student";
  const canManage = role === "hod" || role === "professor";

  const [courses, setCourses] = useState<CourseItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const loadCourses = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      setCourses(await apiRequest<CourseItem[]>("/api/courses"));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load courses.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadCourses();
  }, [loadCourses]);

  async function registerCourse(course: CourseItem) {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/courses/${course.id}/register`, { method: "POST" });
      setSuccessMsg(`Successfully registered for ${course.code} — ${course.name}.`);
      await loadCourses();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Registration failed.");
    }
  }

  async function deleteCourse(course: CourseItem) {
    if (!window.confirm(`Delete course "${course.code} — ${course.name}"?`)) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/courses/${course.id}`, { method: "DELETE" });
      setSuccessMsg(`Deleted course ${course.code}.`);
      await loadCourses();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not delete course.");
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>{role === "student" ? "Course Catalog & Registration" : "Managed Courses"}</h3>
            <p className="card-subtitle">
              {role === "student"
                ? "Browse available courses, register, and complete published Q&A activities."
                : "View and manage courses, learning material, and student activities."}
            </p>
          </div>
          {canManage && <Link className="btn btn-primary" href="/courses/new">Add Course</Link>}
        </div>

        {loading ? (
          <div className="empty-state">Loading courses...</div>
        ) : courses.length === 0 ? (
          <div className="empty-state">No courses found.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Course Name</th>
                  <th>Professor</th>
                  <th>Duration</th>
                  {role === "student" ? <th>Progress</th> : <th className="col-numeric">Enrolled</th>}
                  <th>Status</th>
                  <th className="col-action">Actions</th>
                </tr>
              </thead>
              <tbody>
                {courses.map((c) => (
                  <tr key={c.id}>
                    <td><span className="erp-code-pill">{c.code}</span></td>
                    <td>
                      <div className="cell-primary">{c.name}</div>
                      <div className="muted" style={{ fontSize: 12 }}>{c.department_name || "General"} · {c.academic_year}</div>
                    </td>
                    <td>{c.professor_name}</td>
                    <td className="cell-nowrap">{c.duration}</td>
                    {role === "student" ? (
                      <td style={{ minWidth: 120 }}>
                        {c.is_registered ? (
                          <>
                            <div style={{ fontSize: 11.5, marginBottom: 3 }}>{c.progress_percent ?? 0}% ({c.registration_status})</div>
                            <div className="progress-track"><div className="progress-fill" style={{ width: `${c.progress_percent ?? 0}%` }} /></div>
                          </>
                        ) : (
                          <span className="muted">Not registered</span>
                        )}
                      </td>
                    ) : (
                      <td className="col-numeric">{c.enrolled_count ?? 0}</td>
                    )}
                    <td><span className={`erp-badge ${c.status === "Published" ? "erp-badge-success" : "erp-badge-neutral"}`}>{c.status}</span></td>
                    <td className="col-action">
                      <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                        <Link className="btn btn-sm" href={`/courses/${c.id}`}>View</Link>
                        {role === "student" && !c.is_registered && (
                          <button type="button" className="btn btn-sm btn-primary" onClick={() => registerCourse(c)}>Register</button>
                        )}
                        {canManage && (
                          <>
                            <Link className="btn btn-sm" href={`/courses/${c.id}/edit`}>Edit</Link>
                            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => deleteCourse(c)}>Delete</button>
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
