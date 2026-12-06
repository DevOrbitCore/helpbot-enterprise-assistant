<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ isEdit ? "Edit Fee Assignment" : "Assign Fee to Student" }}</h3>
          <p class="card-subtitle">Assigned fees immediately appear on the selected student's Fee Dashboard.</p>
        </div>
      </div>

      <form @submit.prevent="handleSave">
        <div class="erp-form-grid">
          <label v-if="!isEdit" class="erp-field">
            <span class="erp-field-label">Select Student *</span>
            <select v-model.number="form.student_id" class="erp-select" required>
              <option v-for="s in students" :key="s.id" :value="s.id">
                {{ s.full_name }} ({{ s.member_code || s.username }})
              </option>
            </select>
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Fee Title *</span>
            <input v-model="form.title" class="erp-input" placeholder="e.g. Semester Tuition Fee" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Amount (USD) *</span>
            <input v-model.number="form.amount" type="number" min="1" step="0.01" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Due Date *</span>
            <input v-model="form.due_date" type="date" class="erp-input" required />
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Description</span>
            <textarea v-model="form.description" class="erp-textarea"></textarea>
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : (isEdit ? "Update Fee" : "Assign Fee") }}
          </button>
          <router-link class="btn" to="/fees">Cancel</router-link>
        </div>
      </form>
    </section>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from "vue";
import { useRoute, useRouter } from "vue-router";
import { apiRequest } from "../services/api.js";

const route = useRoute();
const router = useRouter();
const feeId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => Boolean(feeId.value));

const students = ref([]);
const saving = ref(false);
const error = ref("");
const form = reactive({
  student_id: null,
  title: "",
  description: "",
  amount: 100,
  due_date: "",
});

onMounted(async () => {
  try {
    if (!isEdit.value) {
      students.value = await apiRequest("/api/users?role=student");
      if (students.value.length) form.student_id = students.value[0].id;
    } else {
      const res = await apiRequest("/api/fees");
      const found = (res.fees || []).find((f) => f.id === feeId.value);
      if (found) {
        form.title = found.title;
        form.description = found.description;
        form.amount = found.amount;
        form.due_date = found.due_date;
      }
    }
  } catch (err) {
    error.value = err.message || "Could not load fee form.";
  }
});

async function handleSave() {
  saving.value = true;
  error.value = "";
  try {
    if (isEdit.value) {
      await apiRequest(`/api/fees/${feeId.value}`, {
        method: "PUT",
        body: JSON.stringify({
          title: form.title,
          description: form.description,
          amount: form.amount,
          due_date: form.due_date,
        }),
      });
    } else {
      await apiRequest("/api/fees", {
        method: "POST",
        body: JSON.stringify(form),
      });
    }
    router.push("/fees");
  } catch (err) {
    error.value = err.message || "Unable to save fee assignment.";
  } finally {
    saving.value = false;
  }
}
</script>
