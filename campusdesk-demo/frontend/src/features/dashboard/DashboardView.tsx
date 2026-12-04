"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import type { DashboardSummary } from "@/types/erp";

export function DashboardView() {
  const [summary, setSummary] = useState<DashboardSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    apiRequest<DashboardSummary>("/api/dashboard/summary")
      .then((data) => {
        if (active) setSummary(data);
      })
      .catch((err) => {
        if (active) setError(err instanceof Error ? err.message : "Failed to load dashboard.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  if (error) return <div className="notice-box danger">{error}</div>;
  if (loading || !summary) {
    return (
      <div className="card">
        <p className="muted">Loading dashboard metrics...</p>
      </div>
    );
  }

  if (summary.role === "hod") {
    const m = summary.metrics;
    return (
      <div>
        <div className="kpi-grid">
          <div className="kpi-card"><div className="kpi-label">Total Students</div><div className="kpi-value">{m.total_students}</div></div>
          <div className="kpi-card"><div className="kpi-label">Total Professors</div><div className="kpi-value">{m.total_professors}</div></div>
          <div className="kpi-card"><div className="kpi-label">Active Courses</div><div className="kpi-value">{m.total_courses}</div></div>
          <div className="kpi-card"><div className="kpi-label">Pending Approvals</div><div className="kpi-value crimson">{m.pending_profile_approvals}</div></div>
          <div className="kpi-card"><div className="kpi-label">Course Registrations</div><div className="kpi-value">{m.course_registrations}</div></div>
          <div className="kpi-card"><div className="kpi-label">Exam Attempts</div><div className="kpi-value">{m.exam_attempts}</div></div>
          <div className="kpi-card"><div className="kpi-label">Fees Collected</div><div className="kpi-value accent">${Number(m.total_fees_collected).toFixed(2)}</div></div>
          <div className="kpi-card"><div className="kpi-label">Outstanding Fees</div><div className="kpi-value crimson">${Number(m.outstanding_fees).toFixed(2)}</div></div>
        </div>
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Administrative Operations</h3>
              <p className="card-subtitle">Direct access to departmental management workflows.</p>
            </div>
          </div>
          <div className="toolbar">
            <Link className="btn btn-primary" href="/users/new">Add User Account</Link>
            <Link className="btn" href="/approvals">Review Profile Approvals</Link>
            <Link className="btn" href="/courses">Manage Courses</Link>
            <Link className="btn" href="/fees">Fee Collection Overview</Link>
            <Link className="btn" href="/exams">Examination Oversight</Link>
          </div>
        </section>
      </div>
    );
  }

  if (summary.role === "professor") {
    const m = summary.metrics;
    return (
      <div>
        <div className="kpi-grid">
          <div className="kpi-card"><div className="kpi-label">Assigned Courses</div><div className="kpi-value accent">{m.assigned_courses}</div></div>
          <div className="kpi-card"><div className="kpi-label">Enrolled Students</div><div className="kpi-value">{m.enrolled_students}</div></div>
          <div className="kpi-card"><div className="kpi-label">Pending Activity Reviews</div><div className="kpi-value crimson">{m.pending_activity_reviews}</div></div>
          <div className="kpi-card"><div className="kpi-label">Managed Examinations</div><div className="kpi-value">{m.managed_exams}</div></div>
        </div>
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Faculty Actions</h3>
              <p className="card-subtitle">Profile verification status: <strong>{summary.profile_status}</strong></p>
            </div>
          </div>
          <div className="toolbar">
            <Link className="btn btn-primary" href="/courses/new">Create Course</Link>
            <Link className="btn" href="/exams/new">Create Examination</Link>
            <Link className="btn" href="/library/upload">Upload Library PDF</Link>
            <Link className="btn" href="/fees/new">Assign Student Fee</Link>
            <Link className="btn" href="/profile">My Profile</Link>
          </div>
        </section>
      </div>
    );
  }

  const m = summary.metrics;
  return (
    <div>
      <div className="kpi-grid">
        <div className="kpi-card"><div className="kpi-label">Profile Status</div><div className="kpi-value accent">{summary.profile_status}</div></div>
        <div className="kpi-card"><div className="kpi-label">Registered Courses</div><div className="kpi-value">{m.registered_courses}</div></div>
        <div className="kpi-card"><div className="kpi-label">Completed Activities</div><div className="kpi-value">{m.completed_activities}</div></div>
        <div className="kpi-card"><div className="kpi-label">Outstanding Fees</div><div className="kpi-value crimson">${Number(m.outstanding_balance).toFixed(2)}</div></div>
      </div>
      <section className="card">
        <div className="card-header">
          <div>
            <h3>Student Services</h3>
            <p className="card-subtitle">Access your profile, courses, library materials, fees, and examinations.</p>
          </div>
        </div>
        <div className="toolbar">
          <Link className="btn btn-primary" href="/profile">View My Profile</Link>
          <Link className="btn" href="/courses">Course Registration</Link>
          <Link className="btn" href="/library">Academic Library</Link>
          <Link className="btn" href="/fees">Fee Dashboard</Link>
          <Link className="btn" href="/exams">Online Exams</Link>
        </div>
      </section>
    </div>
  );
}
