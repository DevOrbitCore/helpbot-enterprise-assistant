<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading profile form...</span>
    </div>

    <section v-else-if="profile && !profile.is_editable" class="card">
      <div class="card-header"><h3>Profile Locked</h3></div>
      <p class="muted">
        Your profile is currently <strong>{{ profile.status }}</strong> and cannot be modified.
      </p>
      <div class="erp-form-actions">
        <router-link class="btn" to="/profile">Back to Profile</router-link>
      </div>
    </section>

    <section v-else-if="profile" class="card">
      <div class="card-header">
        <div>
          <h3>Edit {{ profile.profile_type === "student" ? "Student" : "Professor" }} Profile</h3>
          <p class="card-subtitle">Update your permitted profile fields, then save and submit to the office.</p>
        </div>
      </div>

      <form @submit.prevent="handleSave">
        <div class="erp-form-grid">
          <label class="erp-field">
            <span class="erp-field-label">Full Name *</span>
            <input v-model="form.full_name" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Phone Number</span>
            <input v-model="form.phone" class="erp-input" />
          </label>

          <template v-if="profile.profile_type === 'student'">
            <label class="erp-field">
              <span class="erp-field-label">Course / Program</span>
              <input v-model="form.program" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Academic Year</span>
              <input v-model="form.academic_year" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Guardian Contact</span>
              <input v-model="form.guardian_contact" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Profile Photo URL</span>
              <input v-model="form.photo_url" class="erp-input" placeholder="https://..." />
            </label>
            <label class="erp-field full-span">
              <span class="erp-field-label">Residential Address</span>
              <input v-model="form.address" class="erp-input" />
            </label>
          </template>

          <template v-else>
            <label class="erp-field">
              <span class="erp-field-label">Designation</span>
              <input v-model="form.designation" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Office Location</span>
              <input v-model="form.office_location" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Qualification</span>
              <input v-model="form.qualification" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Specialization</span>
              <input v-model="form.specialization" class="erp-input" />
            </label>
          </template>

          <label class="erp-field full-span">
            <span class="erp-field-label">Bio / Notes</span>
            <textarea v-model="form.bio" class="erp-textarea"></textarea>
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : "Save Profile Changes" }}
          </button>
          <router-link class="btn" to="/profile">Cancel</router-link>
        </div>
      </form>
    </section>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { apiRequest } from "../services/api.js";

const router = useRouter();
const profile = ref(null);
const loading = ref(true);
const saving = ref(false);
const error = ref("");
const form = reactive({
  full_name: "",
  phone: "",
  photo_url: "",
  address: "",
  program: "",
  academic_year: "",
  guardian_contact: "",
  designation: "",
  office_location: "",
  qualification: "",
  specialization: "",
  bio: "",
});

onMounted(async () => {
  try {
    const data = await apiRequest("/api/profiles/me");
    profile.value = data;
    Object.keys(form).forEach((k) => {
      if (data[k] !== undefined && data[k] !== null) form[k] = data[k];
    });
  } catch (err) {
    error.value = err.message || "Could not load profile.";
  } finally {
    loading.value = false;
  }
});

async function handleSave() {
  saving.value = true;
  error.value = "";
  try {
    await apiRequest("/api/profiles/me", {
      method: "PUT",
      body: JSON.stringify(form),
    });
    router.push("/profile");
  } catch (err) {
    error.value = err.message || "Failed to update profile.";
  } finally {
    saving.value = false;
  }
}
</script>
