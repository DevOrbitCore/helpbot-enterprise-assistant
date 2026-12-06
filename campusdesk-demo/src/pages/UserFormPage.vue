<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="successMsg" class="notice-box success" role="status">{{ successMsg }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ isEdit ? "Edit User Account" : "Create New User Account" }}</h3>
          <p class="card-subtitle">All accounts are persisted in the ERP database with hashed credentials.</p>
        </div>
      </div>

      <form @submit.prevent="handleSubmit">
        <div class="erp-form-grid">
          <label class="erp-field">
            <span class="erp-field-label">Full Name *</span>
            <input v-model="form.full_name" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Username *</span>
            <input v-model="form.username" class="erp-input" :disabled="isEdit" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Institutional Email *</span>
            <input v-model="form.email" type="email" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Role *</span>
            <select v-model="form.role" class="erp-select" required>
              <option value="student">Student</option>
              <option value="professor">Professor</option>
              <option value="hod">HOD</option>
            </select>
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Department</span>
            <select v-model="form.department_id" class="erp-select">
              <option :value="null">Unassigned</option>
              <option v-for="d in departments" :key="d.id" :value="d.id">
                {{ d.code }} — {{ d.name }}
              </option>
            </select>
          </label>
          <label v-if="!isEdit" class="erp-field">
            <span class="erp-field-label">Initial Password (min 8 chars) *</span>
            <input v-model="form.password" type="password" class="erp-input" minlength="8" required />
          </label>
          <label v-if="!isEdit && form.role === 'student'" class="erp-field">
            <span class="erp-field-label">Academic Program</span>
            <input v-model="form.program" class="erp-input" placeholder="e.g. B.Sc. Computer Science" />
          </label>
          <label v-if="!isEdit && form.role === 'student'" class="erp-field">
            <span class="erp-field-label">Academic Year</span>
            <input v-model="form.academic_year" class="erp-input" placeholder="e.g. Year 1 (2026-2027)" />
          </label>
          <label v-if="!isEdit && form.role === 'professor'" class="erp-field">
            <span class="erp-field-label">Designation</span>
            <input v-model="form.designation" class="erp-input" placeholder="e.g. Assistant Professor" />
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : (isEdit ? "Save Changes" : "Create Account") }}
          </button>
          <router-link class="btn" to="/users">Cancel</router-link>
        </div>
      </form>
    </section>

    <section v-if="isEdit" class="card">
      <div class="card-header">
        <div>
          <h3>Reset User Password</h3>
          <p class="card-subtitle">Revokes existing active sessions and sets a newly hashed password.</p>
        </div>
      </div>
      <form class="erp-form-grid" @submit.prevent="handlePasswordReset">
        <label class="erp-field">
          <span class="erp-field-label">New Password (min 8 characters) *</span>
          <input v-model="newPassword" type="password" class="erp-input" minlength="8" required />
        </label>
        <div class="erp-field" style="justify-content: flex-end">
          <button type="submit" class="btn btn-danger" :disabled="resetting">
            {{ resetting ? "Resetting..." : "Reset Password" }}
          </button>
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
const userId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => Boolean(userId.value));

const departments = ref([]);
const saving = ref(false);
const resetting = ref(false);
const error = ref("");
const successMsg = ref("");
const newPassword = ref("");

const form = reactive({
  full_name: "",
  username: "",
  email: "",
  role: "student",
  department_id: null,
  password: "",
  program: "",
  academic_year: "Year 1 (2026-2027)",
  designation: "Assistant Professor",
});

onMounted(async () => {
  try {
    departments.value = await apiRequest("/api/departments");
    if (isEdit.value) {
      const u = await apiRequest(`/api/users/${userId.value}`);
      form.full_name = u.full_name;
      form.username = u.username;
      form.email = u.email;
      form.role = u.role;
      form.department_id = u.department_id;
    } else if (departments.value.length) {
      form.department_id = departments.value[0].id;
    }
  } catch (err) {
    error.value = err.message || "Failed to load user details.";
  }
});

async function handleSubmit() {
  saving.value = true;
  error.value = "";
  try {
    if (isEdit.value) {
      await apiRequest(`/api/users/${userId.value}`, {
        method: "PUT",
        body: JSON.stringify({
          full_name: form.full_name,
          email: form.email,
          role: form.role,
          department_id: form.department_id,
        }),
      });
    } else {
      await apiRequest("/api/users", {
        method: "POST",
        body: JSON.stringify(form),
      });
    }
    router.push("/users");
  } catch (err) {
    error.value = err.message || "Unable to save user.";
  } finally {
    saving.value = false;
  }
}

async function handlePasswordReset() {
  resetting.value = true;
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/users/${userId.value}/reset-password`, {
      method: "POST",
      body: JSON.stringify({ new_password: newPassword.value }),
    });
    newPassword.value = "";
    successMsg.value = "Password reset completed and active sessions revoked.";
  } catch (err) {
    error.value = err.message || "Unable to reset password.";
  } finally {
    resetting.value = false;
  }
}
</script>
