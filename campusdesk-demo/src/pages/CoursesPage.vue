<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="successMsg" class="notice-box success" role="status">{{ successMsg }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ role === "student" ? "Course Catalog & Registration" : "Managed Courses" }}</h3>
          <p class="card-subtitle">
            {{ role === "student"
              ? "Browse available courses, register, and complete published Q&A activities."
              : "View and manage courses, learning material, and student activities." }}
          </p>
        </div>
        <div class="toolbar">
          <router-link v-if="canManage" class="btn btn-primary" to="/courses/new">Add Course</router-link>
        </div>
      </div>

      <div v-if="loading" class="loading-state" role="status" aria-live="polite">
        <span class="spinner" aria-hidden="true"></span>
        <span>Loading courses...</span>
      </div>
      <div v-else-if="!courses.length" class="empty-state">No courses found.</div>
      <div v-else class="table-wrap">
        <table class="data-table">
          <thead>
            <tr>
              <th>Code</th>
              <th>Course Name</th>
              <th>Professor</th>
              <th>Duration</th>
              <th v-if="role === 'student'">Progress</th>
              <th v-else class="col-numeric">Enrolled</th>
              <th>Status</th>
              <th class="col-action">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="c in courses" :key="c.id">
              <td><span class="erp-code-pill">{{ c.code }}</span></td>
              <td>
                <div class="cell-primary">{{ c.name }}</div>
                <div class="muted text-xs">{{ c.department_name || "General" }} · {{ c.academic_year }}</div>
              </td>
              <td>{{ c.professor_name }}</td>
              <td class="cell-nowrap">{{ c.duration }}</td>
              <td v-if="role === 'student'" style="min-width: 130px">
                <template v-if="c.is_registered">
                  <div class="text-xs" style="margin-bottom: 4px; font-weight: 500">
                    {{ c.progress_percent }}% ({{ c.registration_status }})
                  </div>
                  <div class="progress-track">
                    <div class="progress-fill" :style="{ width: `${c.progress_percent}%` }"></div>
                  </div>
                </template>
                <span v-else class="muted text-xs">Not registered</span>
              </td>
              <td v-else class="col-numeric">{{ c.enrolled_count ?? 0 }}</td>
              <td>
                <span class="erp-badge" :class="c.status === 'Published' ? 'erp-badge-success' : 'erp-badge-neutral'">
                  {{ c.status }}
                </span>
              </td>
              <td class="col-action">
                <div class="toolbar toolbar-end">
                  <router-link class="btn btn-sm" :to="`/courses/${c.id}`">View</router-link>
                  <button
                    v-if="role === 'student' && !c.is_registered"
                    type="button"
                    class="btn btn-sm btn-primary"
                    @click="registerCourse(c)"
                  >
                    Register
                  </button>
                  <router-link v-if="canManage" class="btn btn-sm" :to="`/courses/${c.id}/edit`">Edit</router-link>
                  <button
                    v-if="canManage"
                    type="button"
                    class="btn btn-sm btn-subtle-danger"
                    @click="deleteCourse(c)"
                  >
                    Delete
                  </button>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from "vue";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const role = computed(() => authStore.user?.role || "student");
const canManage = computed(() => role.value === "hod" || role.value === "professor");

const courses = ref([]);
const loading = ref(true);
const error = ref("");
const successMsg = ref("");

async function loadCourses() {
  loading.value = true;
  error.value = "";
  try {
    courses.value = await apiRequest("/api/courses");
  } catch (err) {
    error.value = err.message || "Could not load courses.";
  } finally {
    loading.value = false;
  }
}

async function registerCourse(course) {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/courses/${course.id}/register`, { method: "POST" });
    successMsg.value = `Successfully registered for ${course.code} — ${course.name}.`;
    await loadCourses();
  } catch (err) {
    error.value = err.message || "Registration failed.";
  }
}

async function deleteCourse(course) {
  if (!window.confirm(`Delete course "${course.code} — ${course.name}"?`)) return;
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/courses/${course.id}`, { method: "DELETE" });
    successMsg.value = `Deleted course ${course.code}.`;
    await loadCourses();
  } catch (err) {
    error.value = err.message || "Could not delete course.";
  }
}

onMounted(loadCourses);
</script>
