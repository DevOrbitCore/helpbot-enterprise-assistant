<template>
  <div>
    <div class="notice-box warning" role="note">
      <strong>Simulated Demo Payment Gateway:</strong> No real payment provider is connected. Do not
      enter real card numbers, CVV, or banking credentials. Choose a simulated outcome below to test
      database updates and receipt generation.
    </div>

    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading fee details...</span>
    </div>

    <section v-else-if="receiptResult" class="card">
      <div class="card-header">
        <div>
          <h3>Simulated Payment Receipt</h3>
          <p class="card-subtitle">{{ receiptResult.message }}</p>
        </div>
        <span
          class="erp-badge"
          :class="receiptResult.payment_status === 'Success' ? 'erp-badge-success' : 'erp-badge-danger'"
        >
          {{ receiptResult.payment_status }} (Demo)
        </span>
      </div>

      <dl class="erp-kv-list">
        <div class="erp-kv-row"><dt>Receipt Number</dt><dd><code>{{ receiptResult.transaction.receipt_number }}</code></dd></div>
        <div class="erp-kv-row"><dt>Gateway</dt><dd>{{ receiptResult.transaction.payment_method_label }}</dd></div>
        <div class="erp-kv-row"><dt>Amount</dt><dd>${{ Number(receiptResult.transaction.amount).toFixed(2) }}</dd></div>
        <div class="erp-kv-row"><dt>Updated Fee Status</dt><dd>{{ receiptResult.fee.status }}</dd></div>
        <div class="erp-kv-row"><dt>Timestamp</dt><dd>{{ receiptResult.transaction.created_at }}</dd></div>
      </dl>

      <div class="erp-form-actions">
        <router-link class="btn btn-primary" to="/fees">Return to Fee Dashboard</router-link>
      </div>
    </section>

    <section v-else-if="fee" class="card">
      <div class="card-header">
        <div>
          <h3>Review &amp; Confirm Simulated Payment</h3>
          <p class="card-subtitle">{{ fee.title }} — Due {{ fee.due_date }}</p>
        </div>
      </div>

      <dl class="erp-kv-list" style="margin-bottom: 20px">
        <div class="erp-kv-row"><dt>Total Assigned</dt><dd>${{ Number(fee.amount).toFixed(2) }}</dd></div>
        <div class="erp-kv-row"><dt>Already Paid</dt><dd>${{ Number(fee.paid_amount).toFixed(2) }}</dd></div>
        <div class="erp-kv-row"><dt>Remaining Balance</dt><dd><strong>${{ Number(fee.balance_due).toFixed(2) }}</strong></dd></div>
      </dl>

      <form @submit.prevent="submitPayment('success')">
        <div class="erp-form-grid">
          <label class="erp-field">
            <span class="erp-field-label">Payment Amount (USD) *</span>
            <input
              v-model.number="payAmount"
              type="number"
              min="1"
              :max="fee.balance_due"
              step="0.01"
              class="erp-input"
              required
            />
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="processing">
            {{ processing ? "Processing..." : "Simulate Successful Payment" }}
          </button>
          <button
            type="button"
            class="btn btn-subtle-danger"
            :disabled="processing"
            @click="submitPayment('failure')"
          >
            Simulate Payment Failure
          </button>
          <router-link class="btn" to="/fees">Cancel</router-link>
        </div>
      </form>
    </section>
  </div>
</template>

<script setup>
import { onMounted, ref } from "vue";
import { useRoute } from "vue-router";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const route = useRoute();
const fee = ref(null);
const payAmount = ref(0);
const loading = ref(true);
const processing = ref(false);
const error = ref("");
const receiptResult = ref(null);

onMounted(async () => {
  try {
    const res = await apiRequest("/api/fees");
    const found = (res.fees || []).find((f) => f.id === Number(route.params.id));
    if (!found) {
      error.value = "Fee assignment not found.";
    } else {
      fee.value = found;
      payAmount.value = Number(found.balance_due);
    }
  } catch (err) {
    error.value = err.message || "Could not load fee details.";
  } finally {
    loading.value = false;
  }
});

async function submitPayment(outcome) {
  processing.value = true;
  error.value = "";
  try {
    receiptResult.value = await apiRequest(`/api/fees/${route.params.id}/pay-demo`, {
      method: "POST",
      body: JSON.stringify({ amount: payAmount.value, outcome }),
    });
    await authStore.refreshNotifications();
  } catch (err) {
    error.value = err.message || "Payment simulation failed.";
  } finally {
    processing.value = false;
  }
}
</script>
