<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ isEdit ? "Edit Library Material" : "Upload PDF Study Material" }}</h3>
          <p class="card-subtitle">Only validated PDF files (.pdf) are accepted in the Academic Library.</p>
        </div>
      </div>

      <form @submit.prevent="handleSave">
        <div class="erp-form-grid">
          <label class="erp-field">
            <span class="erp-field-label">Book / Material Title *</span>
            <input v-model="form.title" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Subject / Category *</span>
            <input v-model="form.subject" class="erp-input" placeholder="e.g. Algorithms, Systems" required />
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Description</span>
            <textarea v-model="form.description" class="erp-textarea"></textarea>
          </label>
          <label v-if="!isEdit" class="erp-field full-span">
            <span class="erp-field-label">PDF Document (.pdf) *</span>
            <input
              type="file"
              accept="application/pdf,.pdf"
              class="erp-input"
              required
              @change="onFileChange"
            />
          </label>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : (isEdit ? "Update Material" : "Upload PDF") }}
          </button>
          <router-link class="btn" to="/library">Cancel</router-link>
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
const bookId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => Boolean(bookId.value));

const selectedFile = ref(null);
const saving = ref(false);
const error = ref("");
const form = reactive({
  title: "",
  subject: "",
  description: "",
});

function onFileChange(event) {
  selectedFile.value = event.target.files?.[0] || null;
}

onMounted(async () => {
  if (!isEdit.value) return;
  try {
    const books = await apiRequest("/api/library");
    const found = books.find((b) => b.id === bookId.value);
    if (found) {
      form.title = found.title;
      form.subject = found.subject;
      form.description = found.description;
    }
  } catch (err) {
    error.value = err.message || "Could not load book metadata.";
  }
});

async function handleSave() {
  saving.value = true;
  error.value = "";
  try {
    if (isEdit.value) {
      await apiRequest(`/api/library/${bookId.value}`, {
        method: "PUT",
        body: JSON.stringify(form),
      });
    } else {
      if (!selectedFile.value) {
        error.value = "Please select a PDF file to upload.";
        saving.value = false;
        return;
      }
      const fd = new FormData();
      fd.append("title", form.title);
      fd.append("subject", form.subject);
      fd.append("description", form.description);
      fd.append("file", selectedFile.value);
      await apiRequest("/api/library", { method: "POST", body: fd });
    }
    router.push("/library");
  } catch (err) {
    error.value = err.message || "Failed to save library material.";
  } finally {
    saving.value = false;
  }
}
</script>
