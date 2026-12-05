<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading fee records...</span>
    </div>

    <template v-else-if="data">
      <div class="kpi-grid">
        <div class="kpi-card">
          <div class="kpi-label">Total Assigned Fees</div>
          <div class="kpi-value">${{ Number(data.summary.total_assigned).toFixed(2) }}</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Paid Fees</div>
          <div class="kpi-value accent">${{ Number(data.summary.total_paid).toFixed(2) }}</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Pending Items</div>
          <div class="kpi-value">{{ data.summary.pending_count }}</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Outstanding Balance</div>
          <div class="kpi-value crimson">${{ Number(data.summary.outstanding_balance).toFixed(2) }}</div>
        </div>
      </div>

      <section class="card">
        <div class="card-header">
          <div>
            <h3>{{ role === "student" ? "My Fee Breakdown" : "Student Fee Assignments" }}</h3>
            <p class="card-subtitle">All fee records and demo payment statuses are retrieved live from the ERP database.</p>
          </div>
          <router-link v-if="canManage" class="btn btn-primary" to="/fees/new">Assign Fee</router-link>
        </div>

        <div v-if="!data.fees.length" class="empty-state">No fee assignments found.</div>
        <div v-else class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th v-if="canManage">Student</th>
                <th>Fee Title</th>
                <th class="col-numeric">Assigned</th>
                <th class="col-numeric">Paid</th>
                <th class="col-numeric">Balance</th>
                <th>Due Date</th>
                <th>Status</th>
                <th class="col-action">Action</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="f in data.fees" :key="f.id">
                <td v-if="canManage">
                  <div class="cell-primary">{{ f.student_name }}</div>
                  <div class="muted text-xs">{{ f.student_code }}</div>
                </td>
                <td>
                  <div class="cell-primary">{{ f.title }}</div>
                  <div class="muted text-xs">{{ f.description }}</div>
                </td>
                <td class="col-numeric">${{ Number(f.amount).toFixed(2) }}</td>
                <td class="col-numeric">${{ Number(f.paid_amount).toFixed(2) }}</td>
                <td class="col-numeric">${{ Number(f.balance_due).toFixed(2) }}</td>
                <td class="cell-nowrap">{{ f.due_date }}</td>
                <td>
                  <span class="erp-badge" :class="feeBadge(f.status)">{{ f.status }}</span>
                </td>
                <td class="col-action">
                  <router-link
                    v-if="role === 'student' && f.status !== 'Paid'"
                    class="btn btn-sm btn-primary"
                    :to="`/fees/${f.id}/pay`"
                  >
                    Pay Now (Demo)
                  </router-link>
                  <router-link
                    v-else-if="canManage"
                    class="btn btn-sm"
                    :to="`/fees/${f.id}/edit`"
                  >
                    Edit
                  </router-link>
                  <span v-else class="muted text-xs">Settled</span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <div>
            <h3>Payment Transaction History (Simulated / Demo)</h3>
            <p class="card-subtitle">All recorded transactions are simulated demonstration receipts — no real payment provider is used.</p>
          </div>
        </div>
        <div v-if="!data.transactions.length" class="empty-state">No payment transactions recorded yet.</div>
        <div v-else class="table-wrap">
          <table class="data-table">
            <thead>
              <tr>
                <th>Receipt Number</th>
                <th v-if="canManage">Student</th>
                <th>Fee Item</th>
                <th class="col-numeric">Amount</th>
                <th>Gateway</th>
                <th>Status</th>
                <th>Date</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="t in data.transactions" :key="t.id">
                <td><code>{{ t.receipt_number }}</code></td>
                <td v-if="canManage">{{ t.student_name }}</td>
                <td class="cell-primary">{{ t.fee_title }}</td>
                <td class="col-numeric">${{ Number(t.amount).toFixed(2) }}</td>
                <td>{{ t.payment_method_label }}</td>
                <td>
                  <span class="erp-badge" :class="t.status === 'Success' ? 'erp-badge-success' : 'erp-badge-danger'">
                    {{ t.status }}
                  </span>
                </td>
                <td class="cell-nowrap">{{ t.created_at }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from "vue";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const role = computed(() => authStore.user?.role || "student");
const canManage = computed(() => role.value === "hod" || role.value === "professor");

const data = ref(null);
const loading = ref(true);
const error = ref("");

function feeBadge(st) {
  if (st === "Paid") return "erp-badge-success";
  if (st === "Partial") return "erp-badge-warning";
  return "erp-badge-danger";
}

onMounted(async () => {
  try {
    data.value = await apiRequest("/api/fees");
  } catch (err) {
    error.value = err.message || "Could not load fee records.";
  } finally {
    loading.value = false;
  }
});
</script>
