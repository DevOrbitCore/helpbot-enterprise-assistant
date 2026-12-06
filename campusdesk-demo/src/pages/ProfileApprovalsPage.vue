<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="successMsg" class="notice-box success" role="status">{{ successMsg }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>Student &amp; Professor Profile Approvals</h3>
          <p class="card-subtitle">Review submitted profiles, approve, reject with feedback, or reopen locked records.</p>
        </div>
        <div class="toolbar">
          <select
            v-model="typeFilter"
            class="erp-select erp-select-filter"
            aria-label="Filter by profile type"
            @change="loadProfiles"
          >
            <option value="">All Types</option>
            <option value="student">Students</option>
            <option value="professor">Professors</option>
          </select>
          <select
            v-model="statusFilter"
            class="erp-select erp-select-filter"
            aria-label="Filter by approval status"
            @change="loadProfiles"
          >
            <option value="">All Statuses</option>
            <option value="Submitted">Submitted</option>
            <option value="Approved">Approved</option>
            <option value="Rejected">Rejected</option>
            <option value="Draft">Draft</option>
          </select>
        </div>
      </div>

      <div v-if="loading" class="loading-state" role="status" aria-live="polite">
        <span class="spinner" aria-hidden="true"></span>
        <span>Loading profiles...</span>
      </div>
      <div v-else-if="!profiles.length" class="empty-state">No profiles match the selected filters.</div>
      <div v-else class="table-wrap">
        <table class="data-table">
          <thead>
            <tr>
              <th>Type</th>
              <th>ID Code</th>
              <th>Name &amp; Email</th>
              <th>Department / Details</th>
              <th>Status</th>
              <th class="col-action">Workflow Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="p in profiles" :key="`${p.profile_type}-${p.id}`">
              <td class="capitalize">{{ p.profile_type }}</td>
              <td><span class="erp-code-pill">{{ p.student_code || p.professor_code }}</span></td>
              <td>
                <div class="cell-primary">{{ p.full_name }}</div>
                <div class="muted text-xs">{{ p.email }}</div>
              </td>
              <td>
                <div>{{ p.department_name || "—" }}</div>
                <div class="muted text-xs">
                  {{ p.profile_type === "student" ? (p.program || "No program") : (p.designation || "No designation") }}
                </div>
              </td>
              <td>
                <span class="erp-badge" :class="badgeClass(p.status)">{{ p.status }}</span>
              </td>
              <td class="col-action">
                <div class="toolbar toolbar-end">
                  <button
                    v-if="p.status === 'Submitted'"
                    type="button"
                    class="btn btn-sm btn-primary"
                    @click="approveProfile(p)"
                  >
                    Approve
                  </button>
                  <button
                    v-if="p.status === 'Submitted'"
                    type="button"
                    class="btn btn-sm btn-subtle-danger"
                    @click="rejectProfile(p)"
                  >
                    Reject
                  </button>
                  <button
                    v-if="p.status === 'Approved' || p.status === 'Submitted'"
                    type="button"
                    class="btn btn-sm"
                    @click="reopenProfile(p)"
                  >
                    Reopen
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
import { onMounted, ref } from "vue";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const profiles = ref([]);
const typeFilter = ref("");
const statusFilter = ref("");
const loading = ref(true);
const error = ref("");
const successMsg = ref("");

function badgeClass(st) {
  if (st === "Approved") return "erp-badge-success";
  if (st === "Submitted") return "erp-badge-warning";
  if (st === "Rejected") return "erp-badge-danger";
  return "erp-badge-neutral";
}

async function loadProfiles() {
  loading.value = true;
  error.value = "";
  try {
    const params = new URLSearchParams();
    if (typeFilter.value) params.set("profile_type", typeFilter.value);
    if (statusFilter.value) params.set("status", statusFilter.value);
    const qs = params.toString() ? `?${params.toString()}` : "";
    profiles.value = await apiRequest(`/api/profiles/review${qs}`);
  } catch (err) {
    error.value = err.message || "Could not load profiles.";
  } finally {
    loading.value = false;
  }
}

async function approveProfile(p) {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/approve`, {
      method: "POST",
      body: JSON.stringify({ reason: "Approved by HOD" }),
    });
    successMsg.value = `Approved profile for ${p.full_name}.`;
    await loadProfiles();
    await authStore.refreshNotifications();
  } catch (err) {
    error.value = err.message || "Approval failed.";
  }
}

async function rejectProfile(p) {
  const reason = window.prompt(`Enter rejection reason for ${p.full_name}:`);
  if (!reason || !reason.trim()) return;
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/reject`, {
      method: "POST",
      body: JSON.stringify({ reason: reason.trim() }),
    });
    successMsg.value = `Rejected profile for ${p.full_name} and unlocked it for revision.`;
    await loadProfiles();
    await authStore.refreshNotifications();
  } catch (err) {
    error.value = err.message || "Rejection failed.";
  }
}

async function reopenProfile(p) {
  if (!window.confirm(`Reopen ${p.full_name}'s profile back to Draft so it can be edited?`)) return;
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/profiles/review/${p.profile_type}/${p.id}/reopen`, {
      method: "POST",
      body: JSON.stringify({ reason: "Reopened by HOD for updates" }),
    });
    successMsg.value = `Reopened profile for ${p.full_name}.`;
    await loadProfiles();
    await authStore.refreshNotifications();
  } catch (err) {
    error.value = err.message || "Reopen failed.";
  }
}

onMounted(loadProfiles);
</script>
