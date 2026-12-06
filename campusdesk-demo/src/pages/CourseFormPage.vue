<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ isEdit ? "Edit Course" : "Create New Course" }}</h3>
          <p class="card-subtitle">Define course details, academic term, learning material, and publication status.</p>
        </div>
      </div>

      <form @submit.prevent="handleSave">
        <div class="erp-form-grid">
          <label class="erp-field">
            <span class="erp-field-label">Course Code *</span>
            <input v-model="form.code" class="erp-input" :disabled="isEdit" placeholder="e.g. CS-301" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Course Name *</span>
            <input v-model="form.name" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Department</span>
            <select v-model="form.department_id" class="erp-select">
              <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.code }} — {{ d.name }}</option>
            </select>
          </label>
          <label v-if="authStore.user?.role === 'hod'" class="erp-field">
            <span class="erp-field-label">Assigned Professor</span>
            <select v-model="form.professor_id" class="erp-select">
              <option v-for="p in professors" :key="p.id" :value="p.id">{{ p.full_name }}</option>
            </select>
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Academic Year *</span>
            <input v-model="form.academic_year" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Course Duration *</span>
            <input v-model="form.duration" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Course Status</span>
            <select v-model="form.status" class="erp-select">
              <option value="Published">Published</option>
              <option value="Draft">Draft</option>
              <option value="Archived">Archived</option>
            </select>
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Course Description</span>
            <textarea v-model="form.description" class="erp-textarea"></textarea>
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Learning Material / Syllabus Notes</span>
            <textarea v-model="form.learning_material" class="erp-textarea"></textarea>
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : (isEdit ? "Update Course" : "Create Course") }}
          </button>
          <router-link class="btn" to="/courses">Cancel</router-link>
        </div>
      </form>
    </section>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from "vue";
import { useRoute, useRouter } from "vue-router";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const route = useRoute();
const router = useRouter();
const courseId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => Boolean(courseId.value));

const departments = ref([]);
const professors = ref([]);
const saving = ref(false);
const error = ref("");

const form = reactive({
  code: "",
  name: "",
  description: "",
  department_id: null,
  professor_id: authStore.user?.id || null,
  academic_year: "2026-2027",
  duration: "16 Weeks",
  learning_material: "",
  status: "Published",
});

onMounted(async () => {
  try {
    departments.value = await apiRequest("/api/departments");
    if (authStore.user?.role === "hod") {
      professors.value = await apiRequest("/api/users?role=professor");
      if (professors.value.length) form.professor_id = professors.value[0].id;
    }
    if (isEdit.value) {
      const c = await apiRequest(`/api/courses/${courseId.value}`);
      Object.keys(form).forEach((k) => {
        if (c[k] !== undefined) form[k] = c[k];
      });
    } else if (departments.value.length) {
      form.department_id = authStore.user?.department_id || departments.value[0].id;
    }
  } catch (err) {
    error.value = err.message || "Failed to load course form.";
  }
});

async function handleSave() {
  saving.value = true;
  error.value = "";
  try {
    if (isEdit.value) {
      await apiRequest(`/api/courses/${courseId.value}`, {
        method: "PUT",
        body: JSON.stringify(form),
      });
    } else {
      await apiRequest("/api/courses", {
        method: "POST",
        body: JSON.stringify(form),
      });
    }
    router.push("/courses");
  } catch (err) {
    error.value = err.message || "Could not save course.";
  } finally {
    saving.value = false;
  }
}
</script>
