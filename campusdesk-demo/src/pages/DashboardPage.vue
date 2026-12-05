<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading dashboard metrics...</span>
    </div>

    <template v-else-if="summary">
      <!-- HOD Administrative Dashboard -->
      <template v-if="summary.role === 'hod'">
        <div class="kpi-grid">
          <div class="kpi-card">
            <div class="kpi-label">Total Students</div>
            <div class="kpi-value">{{ summary.metrics.total_students }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Total Professors</div>
            <div class="kpi-value">{{ summary.metrics.total_professors }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Active Courses</div>
            <div class="kpi-value">{{ summary.metrics.total_courses }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Pending Approvals</div>
            <div class="kpi-value crimson">{{ summary.metrics.pending_profile_approvals }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Course Registrations</div>
            <div class="kpi-value">{{ summary.metrics.course_registrations }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Exam Attempts</div>
            <div class="kpi-value">{{ summary.metrics.exam_attempts }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Fees Collected</div>
            <div class="kpi-value accent">${{ Number(summary.metrics.total_fees_collected).toFixed(2) }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Outstanding Fees</div>
            <div class="kpi-value crimson">${{ Number(summary.metrics.outstanding_fees).toFixed(2) }}</div>
          </div>
        </div>

        <section class="card">
          <div class="card-header">
            <div>
              <h3>Administrative Operations</h3>
              <p class="card-subtitle">Direct access to departmental management workflows.</p>
            </div>
          </div>
          <div class="toolbar">
            <router-link class="btn btn-primary" to="/users/new">Add User Account</router-link>
            <router-link class="btn" to="/approvals">Review Profile Approvals</router-link>
            <router-link class="btn" to="/courses">Manage Courses</router-link>
            <router-link class="btn" to="/fees">Fee Collection Overview</router-link>
            <router-link class="btn" to="/exams">Examination Oversight</router-link>
          </div>
        </section>
      </template>

      <!-- Professor Dashboard -->
      <template v-else-if="summary.role === 'professor'">
        <div class="kpi-grid">
          <div class="kpi-card">
            <div class="kpi-label">Assigned Courses</div>
            <div class="kpi-value accent">{{ summary.metrics.assigned_courses }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Enrolled Students</div>
            <div class="kpi-value">{{ summary.metrics.enrolled_students }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Pending Activity Reviews</div>
            <div class="kpi-value crimson">{{ summary.metrics.pending_activity_reviews }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Managed Examinations</div>
            <div class="kpi-value">{{ summary.metrics.managed_exams }}</div>
          </div>
        </div>

        <section class="card">
          <div class="card-header">
            <div>
              <h3>Faculty Actions</h3>
              <p class="card-subtitle">Profile verification status: <strong>{{ summary.profile_status }}</strong></p>
            </div>
          </div>
          <div class="toolbar">
            <router-link class="btn btn-primary" to="/courses/new">Create Course</router-link>
            <router-link class="btn" to="/exams/new">Create Examination</router-link>
            <router-link class="btn" to="/library/upload">Upload Library PDF</router-link>
            <router-link class="btn" to="/fees/new">Assign Student Fee</router-link>
            <router-link class="btn" to="/profile">My Profile</router-link>
          </div>
        </section>
      </template>

      <!-- Student Dashboard -->
      <template v-else>
        <div class="kpi-grid">
          <div class="kpi-card">
            <div class="kpi-label">Profile Status</div>
            <div class="kpi-value accent">{{ summary.profile_status }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Registered Courses</div>
            <div class="kpi-value">{{ summary.metrics.registered_courses }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Completed Activities</div>
            <div class="kpi-value">{{ summary.metrics.completed_activities }}</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Outstanding Fees</div>
            <div class="kpi-value crimson">${{ Number(summary.metrics.outstanding_balance).toFixed(2) }}</div>
          </div>
        </div>

        <section class="card">
          <div class="card-header">
            <div>
              <h3>Student Services</h3>
              <p class="card-subtitle">Access your profile, courses, library materials, fees, and examinations.</p>
            </div>
          </div>
          <div class="toolbar">
            <router-link class="btn btn-primary" to="/profile">View My Profile</router-link>
            <router-link class="btn" to="/courses">Course Registration</router-link>
            <router-link class="btn" to="/library">Academic Library</router-link>
            <router-link class="btn" to="/fees">Fee Dashboard</router-link>
            <router-link class="btn" to="/exams">Online Exams</router-link>
          </div>
        </section>
      </template>
    </template>
  </div>
</template>

<script setup>
import { onMounted, ref } from "vue";
import { apiRequest } from "../services/api.js";

const summary = ref(null);
const loading = ref(true);
const error = ref("");

onMounted(async () => {
  try {
    summary.value = await apiRequest("/api/dashboard/summary");
  } catch (err) {
    error.value = err.message || "Failed to load dashboard.";
  } finally {
    loading.value = false;
  }
});
</script>
