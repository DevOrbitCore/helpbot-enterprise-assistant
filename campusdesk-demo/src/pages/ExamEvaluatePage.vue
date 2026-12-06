<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="successMsg" class="notice-box success" role="status">{{ successMsg }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading examination attempts...</span>
    </div>

    <template v-else-if="exam">
      <section class="card">
        <div class="card-header">
          <div>
            <h3>Evaluate: {{ exam.title }}</h3>
            <p class="card-subtitle">
              {{ exam.course_code }} · Results Status:
              <strong>{{ exam.results_published ? "Published to Students" : "Not Yet Published" }}</strong>
            </p>
          </div>
          <div class="toolbar">
            <router-link class="btn btn-sm" to="/exams">Back to Exams</router-link>
            <button
              v-if="!exam.results_published"
              type="button"
              class="btn btn-sm btn-primary"
              @click="publishResults"
            >
              Publish Results
            </button>
          </div>
        </div>

        <div v-if="!exam.attempts?.length" class="empty-state">No student attempts recorded yet.</div>

        <div v-for="att in exam.attempts" :key="att.id" class="card-subtle">
          <div class="card-header">
            <div>
              <strong>{{ att.student_name }}</strong>
              <span class="muted text-xs erp-inline-meta">{{ att.student_code }}</span>
            </div>
            <div class="toolbar">
              <span class="erp-badge erp-badge-info">{{ att.status }}</span>
              <span class="erp-badge erp-badge-success">Total: {{ att.total_score }} / {{ att.max_score }}</span>
            </div>
          </div>

          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr><th>Question</th><th>Type</th><th>Student Answer</th><th>Marks Awarded</th><th>Feedback</th></tr>
              </thead>
              <tbody>
                <tr v-for="q in exam.questions" :key="q.id">
                  <td>{{ q.prompt }}</td>
                  <td class="cell-nowrap">{{ q.question_type }}</td>
                  <td>{{ getAns(att, q.id)?.answer_text || "—" }}</td>
                  <td class="cell-nowrap">
                    <input
                      v-model.number="evalDrafts[att.id][q.id].marks_awarded"
                      type="number"
                      min="0"
                      :max="q.marks"
                      step="0.5"
                      class="erp-input erp-input-marks"
                      aria-label="Marks awarded"
                    />
                    <span class="muted text-xs erp-inline-meta-tight">/ {{ q.marks }}</span>
                  </td>
                  <td>
                    <input
                      v-model="evalDrafts[att.id][q.id].feedback"
                      class="erp-input erp-input-feedback"
                      aria-label="Question feedback"
                      placeholder="Optional feedback"
                    />
                  </td>
                </tr>
              </tbody>
            </table>
          </div>

          <div class="erp-form-actions">
            <button type="button" class="btn btn-sm btn-primary" @click="saveEvaluation(att.id)">
              Save Attempt Evaluation
            </button>
          </div>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { apiRequest } from "../services/api.js";

const route = useRoute();
const exam = ref(null);
const loading = ref(true);
const error = ref("");
const successMsg = ref("");
const evalDrafts = reactive({});

function getAns(att, qid) {
  return (att.answers || []).find((a) => a.question_id === qid);
}

async function loadExam() {
  loading.value = true;
  error.value = "";
  try {
    const data = await apiRequest(`/api/exams/${route.params.id}`);
    exam.value = data;
    for (const att of data.attempts || []) {
      evalDrafts[att.id] = {};
      for (const q of data.questions || []) {
        const a = getAns(att, q.id);
        evalDrafts[att.id][q.id] = {
          marks_awarded: a?.marks_awarded ?? 0,
          feedback: a?.feedback || "",
        };
      }
    }
  } catch (err) {
    error.value = err.message || "Could not load exam attempts.";
  } finally {
    loading.value = false;
  }
}

async function saveEvaluation(attemptId) {
  error.value = "";
  successMsg.value = "";
  const evaluations = Object.entries(evalDrafts[attemptId] || {}).map(([qid, vals]) => ({
    question_id: Number(qid),
    marks_awarded: Number(vals.marks_awarded),
    feedback: vals.feedback || "",
  }));
  try {
    await apiRequest(`/api/exams/attempts/${attemptId}/evaluate`, {
      method: "POST",
      body: JSON.stringify({ evaluations }),
    });
    successMsg.value = "Attempt evaluation saved.";
    await loadExam();
  } catch (err) {
    error.value = err.message || "Evaluation failed.";
  }
}

async function publishResults() {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/exams/${route.params.id}/publish-results`, { method: "POST" });
    successMsg.value = "Examination results published to students.";
    await loadExam();
  } catch (err) {
    error.value = err.message || "Could not publish results.";
  }
}

onMounted(loadExam);
</script>
