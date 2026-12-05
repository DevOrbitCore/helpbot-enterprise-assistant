<template>
  <div>
    <div v-if="error" class="notice-box danger" role="alert">{{ error }}</div>
    <div v-if="successMsg" class="notice-box success" role="status">{{ successMsg }}</div>
    <div v-if="loading" class="loading-state" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      <span>Loading course workspace...</span>
    </div>

    <template v-else-if="course">
      <section class="card">
        <div class="card-header">
          <div>
            <h3><span class="erp-code-pill">{{ course.code }}</span> {{ course.name }}</h3>
            <p class="card-subtitle">
              Professor: {{ course.professor_name }} · {{ course.department_name || "General" }} · {{ course.duration }}
            </p>
          </div>
          <div class="toolbar">
            <router-link class="btn btn-sm" to="/courses">Back to Courses</router-link>
            <button
              v-if="role === 'student' && !course.is_registered"
              type="button"
              class="btn btn-sm btn-primary"
              @click="registerNow"
            >
              Register for Course
            </button>
            <button
              v-if="canManage"
              type="button"
              class="btn btn-sm btn-primary"
              @click="showNewActivity = !showNewActivity"
            >
              {{ showNewActivity ? "Close Activity Form" : "Add Q&A Activity" }}
            </button>
          </div>
        </div>

        <p style="margin: 0 0 14px">{{ course.description || "No description provided." }}</p>
        <div v-if="course.learning_material" class="notice-box" style="white-space: pre-wrap">
          <strong>Learning Material:</strong><br />{{ course.learning_material }}
        </div>
        <div v-if="role === 'student' && course.is_registered" style="max-width: 340px">
          <div class="text-xs" style="font-weight: 600; margin-bottom: 5px">
            Course Progress: {{ course.registration?.progress_percent || 0 }}% ({{ course.registration?.status }})
          </div>
          <div class="progress-track">
            <div class="progress-fill" :style="{ width: `${course.registration?.progress_percent || 0}%` }"></div>
          </div>
        </div>
      </section>

      <!-- Professor / HOD: Create Q&A Activity Form -->
      <section v-if="canManage && showNewActivity" class="card">
        <div class="card-header"><h3>Create Question-and-Answer Activity</h3></div>
        <form @submit.prevent="createActivity">
          <div class="erp-form-grid">
            <label class="erp-field">
              <span class="erp-field-label">Activity Title *</span>
              <input v-model="newAct.title" class="erp-input" required />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Maximum Marks *</span>
              <input v-model.number="newAct.max_marks" type="number" min="1" step="0.5" class="erp-input" required />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Deadline</span>
              <input v-model="newAct.deadline" type="date" class="erp-input" />
            </label>
            <label class="erp-field">
              <span class="erp-field-label">Publish Immediately</span>
              <select v-model="newAct.is_published" class="erp-select">
                <option :value="true">Published</option>
                <option :value="false">Draft</option>
              </select>
            </label>
            <label class="erp-field full-span">
              <span class="erp-field-label">Instructions</span>
              <textarea v-model="newAct.instructions" class="erp-textarea"></textarea>
            </label>
            <label class="erp-field full-span">
              <span class="erp-field-label">Questions (one per line) *</span>
              <textarea
                v-model="newAct.questionsText"
                class="erp-textarea"
                placeholder="Enter each question on a new line..."
                required
              ></textarea>
            </label>
          </div>
          <div class="erp-form-actions">
            <button type="submit" class="btn btn-primary">Publish Activity</button>
            <button type="button" class="btn" @click="showNewActivity = false">Cancel</button>
          </div>
        </form>
      </section>

      <!-- Activities List -->
      <section class="card">
        <div class="card-header"><h3>Course Q&amp;A Activities</h3></div>
        <div v-if="!course.activities?.length" class="empty-state">No activities created for this course yet.</div>

        <div v-for="act in course.activities" :key="act.id" class="card-subtle">
          <div class="card-header">
            <div>
              <h3>{{ act.title }}</h3>
              <p class="card-subtitle">
                Max Marks: {{ act.max_marks }} · Deadline: {{ act.deadline || "Open" }}
              </p>
            </div>
            <span class="erp-badge" :class="act.is_published ? 'erp-badge-success' : 'erp-badge-neutral'">
              {{ act.is_published ? "Published" : "Draft" }}
            </span>
          </div>
          <p v-if="act.instructions" class="muted" style="margin-bottom: 12px">{{ act.instructions }}</p>

          <!-- Student submission flow -->
          <template v-if="role === 'student'">
            <div v-if="!course.is_registered" class="muted">Register for this course to submit answers.</div>
            <div v-else>
              <div v-for="(q, idx) in act.questions" :key="idx" class="erp-field" style="margin-bottom: 12px">
                <span class="erp-field-label">Q{{ idx + 1 }}. {{ q }}</span>
                <textarea
                  v-model="studentAnswers[act.id][idx]"
                  class="erp-textarea"
                  style="min-height: 68px"
                  placeholder="Write your answer..."
                ></textarea>
              </div>
              <div class="toolbar">
                <button type="button" class="btn btn-sm btn-primary" @click="submitStudentActivity(act)">
                  {{ act.my_submission ? "Update Submission" : "Submit Answers" }}
                </button>
                <span v-if="act.my_submission" class="erp-badge erp-badge-info">
                  {{ act.my_submission.status }}
                  <template v-if="act.my_submission.marks_awarded !== null">
                    · Score: {{ act.my_submission.marks_awarded }} / {{ act.max_marks }}
                  </template>
                </span>
              </div>
              <p v-if="act.my_submission?.feedback" class="notice-box success" style="margin-top: 12px; margin-bottom: 0">
                <strong>Professor Feedback:</strong> {{ act.my_submission.feedback }}
              </p>
            </div>
          </template>

          <!-- Professor / HOD review & grading -->
          <template v-else>
            <ol style="margin: 0 0 14px; padding-left: 20px; font-size: 13px">
              <li v-for="(q, idx) in act.questions" :key="idx" style="margin-bottom: 4px">{{ q }}</li>
            </ol>
            <div v-if="!act.submissions?.length" class="muted">No student submissions yet.</div>
            <div v-else class="table-wrap">
              <table class="data-table">
                <thead>
                  <tr><th>Student</th><th>Answers</th><th>Status</th><th>Marks &amp; Feedback</th><th class="col-action">Grade</th></tr>
                </thead>
                <tbody>
                  <tr v-for="sub in act.submissions" :key="sub.id">
                    <td class="cell-primary">{{ sub.student_name }}</td>
                    <td>
                      <div v-for="(ans, i) in sub.answers" :key="i" class="text-xs" style="margin-bottom: 4px">
                        <strong>A{{ i + 1 }}:</strong> {{ ans }}
                      </div>
                    </td>
                    <td><span class="erp-badge" :class="sub.status === 'Graded' ? 'erp-badge-success' : 'erp-badge-warning'">{{ sub.status }}</span></td>
                    <td>
                      <div class="toolbar">
                        <input
                          v-model.number="gradeDrafts[sub.id].marks_awarded"
                          type="number"
                          min="0"
                          :max="act.max_marks"
                          step="0.5"
                          class="erp-input erp-input-marks"
                          aria-label="Marks awarded"
                          placeholder="Marks"
                        />
                        <input
                          v-model="gradeDrafts[sub.id].feedback"
                          class="erp-input erp-input-feedback"
                          aria-label="Grading feedback"
                          placeholder="Feedback"
                        />
                      </div>
                    </td>
                    <td class="col-action">
                      <button type="button" class="btn btn-sm btn-primary" @click="gradeSub(sub.id)">Save Grade</button>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </template>
        </div>
      </section>
    </template>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { apiRequest } from "../services/api.js";
import { authStore } from "../services/authStore.js";

const route = useRoute();
const role = computed(() => authStore.user?.role || "student");
const canManage = computed(() => role.value === "hod" || role.value === "professor");

const course = ref(null);
const loading = ref(true);
const error = ref("");
const successMsg = ref("");
const showNewActivity = ref(false);

const studentAnswers = reactive({});
const gradeDrafts = reactive({});
const newAct = reactive({
  title: "",
  instructions: "",
  questionsText: "",
  max_marks: 10,
  deadline: "",
  is_published: true,
});

async function loadCourse() {
  loading.value = true;
  error.value = "";
  try {
    const data = await apiRequest(`/api/courses/${route.params.id}`);
    course.value = data;
    for (const act of data.activities || []) {
      const existing = act.my_submission?.answers || [];
      studentAnswers[act.id] = act.questions.map((_, i) => existing[i] || "");
      for (const sub of act.submissions || []) {
        gradeDrafts[sub.id] = {
          marks_awarded: sub.marks_awarded ?? 0,
          feedback: sub.feedback || "",
        };
      }
    }
  } catch (err) {
    error.value = err.message || "Could not load course.";
  } finally {
    loading.value = false;
  }
}

async function registerNow() {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/courses/${route.params.id}/register`, { method: "POST" });
    successMsg.value = "Registered for course.";
    await loadCourse();
  } catch (err) {
    error.value = err.message || "Registration failed.";
  }
}

async function createActivity() {
  error.value = "";
  successMsg.value = "";
  const questions = newAct.questionsText.split("\n").map((s) => s.trim()).filter(Boolean);
  try {
    await apiRequest(`/api/courses/${route.params.id}/activities`, {
      method: "POST",
      body: JSON.stringify({
        title: newAct.title,
        instructions: newAct.instructions,
        questions,
        max_marks: newAct.max_marks,
        deadline: newAct.deadline,
        is_published: newAct.is_published,
      }),
    });
    newAct.title = "";
    newAct.instructions = "";
    newAct.questionsText = "";
    showNewActivity.value = false;
    successMsg.value = "Activity created successfully.";
    await loadCourse();
  } catch (err) {
    error.value = err.message || "Could not create activity.";
  }
}

async function submitStudentActivity(act) {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/courses/activities/${act.id}/submit`, {
      method: "POST",
      body: JSON.stringify({ answers: studentAnswers[act.id] || [] }),
    });
    successMsg.value = `Submitted answers for "${act.title}".`;
    await loadCourse();
  } catch (err) {
    error.value = err.message || "Submission failed.";
  }
}

async function gradeSub(subId) {
  error.value = "";
  successMsg.value = "";
  try {
    await apiRequest(`/api/courses/submissions/${subId}/grade`, {
      method: "POST",
      body: JSON.stringify(gradeDrafts[subId]),
    });
    successMsg.value = "Grade and feedback saved.";
    await loadCourse();
  } catch (err) {
    error.value = err.message || "Could not save grade.";
  }
}

onMounted(loadCourse);
</script>
