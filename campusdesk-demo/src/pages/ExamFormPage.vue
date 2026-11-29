<template>
  <div>
    <div v-if="error" class="notice-box danger">{{ error }}</div>

    <section class="card">
      <div class="card-header">
        <div>
          <h3>{{ isEdit ? "Edit Online Examination" : "Create Online Examination" }}</h3>
          <p class="card-subtitle">Configure exam schedule, assign students, and build MCQ, True/False, or Short-Answer questions.</p>
        </div>
      </div>

      <form @submit.prevent="handleSave">
        <div class="erp-form-grid">
          <label v-if="!isEdit" class="erp-field">
            <span class="erp-field-label">Course *</span>
            <select v-model.number="form.course_id" class="erp-select" required>
              <option v-for="c in courses" :key="c.id" :value="c.id">{{ c.code }} — {{ c.name }}</option>
            </select>
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Examination Title *</span>
            <input v-model="form.title" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Duration (Minutes) *</span>
            <input v-model.number="form.duration_minutes" type="number" min="5" max="300" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Publication Status</span>
            <select v-model="form.is_published" class="erp-select">
              <option :value="true">Published (Visible to Assigned Students)</option>
              <option :value="false">Draft (Hidden)</option>
            </select>
          </label>
          <label class="erp-field">
            <span class="erp-field-label">Start Date &amp; Time (ISO) *</span>
            <input v-model="form.start_at" type="datetime-local" class="erp-input" required />
          </label>
          <label class="erp-field">
            <span class="erp-field-label">End Date &amp; Time (ISO) *</span>
            <input v-model="form.end_at" type="datetime-local" class="erp-input" required />
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Description</span>
            <textarea v-model="form.description" class="erp-textarea"></textarea>
          </label>
          <label class="erp-field full-span">
            <span class="erp-field-label">Instructions</span>
            <textarea v-model="form.instructions" class="erp-textarea"></textarea>
          </label>
          <div class="erp-field full-span">
            <span class="erp-field-label">Assign Students (leave unchecked to auto-assign enrolled course students)</span>
            <div class="toolbar">
              <label v-for="s in students" :key="s.id" style="display: inline-flex; align-items: center; gap: 5px; font-size: 13px">
                <input v-model="form.assigned_student_ids" type="checkbox" :value="s.id" />
                {{ s.full_name }}
              </label>
            </div>
          </div>
        </div>

        <div class="card-header" style="margin-top: 20px">
          <h3>Examination Questions ({{ form.questions.length }})</h3>
          <button type="button" class="btn btn-sm" @click="addQuestion">Add Question</button>
        </div>

        <div v-for="(q, idx) in form.questions" :key="idx" class="card" style="background: var(--erp-surface-subtle); margin-bottom: 12px">
          <div class="card-header" style="margin-bottom: 10px">
            <strong>Question {{ idx + 1 }}</strong>
            <button
              v-if="form.questions.length > 1"
              type="button"
              class="btn btn-sm btn-subtle-danger"
              @click="form.questions.splice(idx, 1)"
            >
              Remove
            </button>
          </div>
          <div class="erp-form-grid">
            <label class="erp-field">
              <span class="erp-field-label">Question Type</span>
              <select v-model="q.question_type" class="erp-select">
                <option value="mcq">Multiple Choice (MCQ)</option>
                <option value="true_false">True / False</option>
                <option value="short_answer">Short Answer</option>
              </select>
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Marks *</span>
              <input v-model.number="q.marks" type="number" min="1" step="0.5" class="erp-input" required />
            </label>
            <label class="erp-field full-span">
              <span class="erp-field-label">Question Prompt *</span>
              <textarea v-model="q.prompt" class="erp-textarea" style="min-height: 60px" required></textarea>
            </label>
            <label v-if="q.question_type === 'mcq'" class="erp-field">
              <span class="erp-field-label">Options (comma-separated) *</span>
              <input v-model="q.optionsText" class="erp-input" placeholder="Option A, Option B, Option C, Option D" required />
            </label>
            <label v-if="q.question_type !== 'short_answer'" class="erp-field">
              <span class="erp-field-label">Correct Answer *</span>
              <input
                v-model="q.correct_answer"
                class="erp-input"
                :placeholder="q.question_type === 'true_false' ? 'True or False' : 'Exact matching option'"
                required
              />
            </label>
          </div>
        </div>

        <div class="erp-form-actions">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? "Saving..." : (isEdit ? "Save Examination" : "Create Examination") }}
          </button>
          <router-link class="btn" to="/exams">Cancel</router-link>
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
const examId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => Boolean(examId.value));

const courses = ref([]);
const students = ref([]);
const saving = ref(false);
const error = ref("");

const nowLocal = new Date().toISOString().slice(0, 16);
const nextWeekLocal = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 16);

const form = reactive({
  course_id: null,
  title: "",
  description: "",
  instructions: "",
  duration_minutes: 30,
  start_at: nowLocal,
  end_at: nextWeekLocal,
  is_published: true,
  assigned_student_ids: [],
  questions: [
    { question_type: "mcq", prompt: "", optionsText: "", correct_answer: "", marks: 5 },
  ],
});

function addQuestion() {
  form.questions.push({ question_type: "mcq", prompt: "", optionsText: "", correct_answer: "", marks: 5 });
}

onMounted(async () => {
  try {
    courses.value = await apiRequest("/api/courses");
    students.value = await apiRequest("/api/users?role=student");
    if (courses.value.length) form.course_id = courses.value[0].id;
    if (isEdit.value) {
      const e = await apiRequest(`/api/exams/${examId.value}`);
      form.course_id = e.course_id;
      form.title = e.title;
      form.description = e.description;
      form.instructions = e.instructions;
      form.duration_minutes = e.duration_minutes;
      form.start_at = (e.start_at || "").slice(0, 16);
      form.end_at = (e.end_at || "").slice(0, 16);
      form.is_published = Boolean(e.is_published);
      form.assigned_student_ids = e.assigned_student_ids || [];
      form.questions = (e.questions || []).map((q) => ({
        question_type: q.question_type,
        prompt: q.prompt,
        optionsText: (q.options || []).join(", "),
        correct_answer: q.correct_answer || "",
        marks: q.marks,
      }));
    }
  } catch (err) {
    error.value = err.message || "Could not load exam form.";
  }
});

async function handleSave() {
  saving.value = true;
  error.value = "";
  const formattedQuestions = form.questions.map((q) => ({
    question_type: q.question_type,
    prompt: q.prompt,
    options:
      q.question_type === "mcq"
        ? q.optionsText.split(",").map((o) => o.trim()).filter(Boolean)
        : q.question_type === "true_false"
        ? ["True", "False"]
        : [],
    correct_answer: q.question_type === "short_answer" ? "" : q.correct_answer,
    marks: Number(q.marks),
  }));

  try {
    const body = {
      course_id: form.course_id,
      title: form.title,
      description: form.description,
      instructions: form.instructions,
      duration_minutes: Number(form.duration_minutes),
      start_at: form.start_at,
      end_at: form.end_at,
      is_published: form.is_published,
      assigned_student_ids: form.assigned_student_ids,
      questions: formattedQuestions,
    };
    if (isEdit.value) {
      await apiRequest(`/api/exams/${examId.value}`, { method: "PUT", body: JSON.stringify(body) });
    } else {
      await apiRequest("/api/exams", { method: "POST", body: JSON.stringify(body) });
    }
    router.push("/exams");
  } catch (err) {
    error.value = err.message || "Failed to save examination.";
  } finally {
    saving.value = false;
  }
}
</script>
