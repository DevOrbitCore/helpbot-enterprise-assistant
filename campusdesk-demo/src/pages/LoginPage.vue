<template>
  <div class="login-shell">
    <section class="login-card" aria-label="CampusDesk Academic ERP Sign In">
      <div class="login-brand">
        <span class="brand-mark" aria-hidden="true">CD</span>
        <div>
          <h1>CampusDesk ERP</h1>
          <p>Role-Based Academic Management Portal</p>
        </div>
      </div>

      <div v-if="errorMessage" class="notice-box danger" role="alert">
        {{ errorMessage }}
      </div>

      <form @submit.prevent="handleSubmit">
        <div class="erp-field" style="margin-bottom: 14px">
          <label class="erp-field-label" for="login-identifier">Username or Email</label>
          <input
            id="login-identifier"
            v-model="identifier"
            type="text"
            class="erp-input"
            autocomplete="username"
            placeholder="Enter your institutional username or email"
            required
          />
        </div>

        <div class="erp-field" style="margin-bottom: 18px">
          <label class="erp-field-label" for="login-password">Password</label>
          <input
            id="login-password"
            v-model="password"
            type="password"
            class="erp-input"
            autocomplete="current-password"
            placeholder="Enter your password"
            required
          />
        </div>

        <button
          type="submit"
          class="btn btn-primary"
          style="width: 100%"
          :disabled="authStore.loading"
        >
          {{ authStore.loading ? "Signing in..." : "Sign In" }}
        </button>
      </form>

      <p class="muted" style="margin: 16px 0 0; font-size: 12px">
        Authorized access for HOD, Professor, and Student accounts. Refer to project documentation
        for initial seeded development accounts.
      </p>
    </section>
  </div>
</template>

<script setup>
import { ref } from "vue";
import { useRoute, useRouter } from "vue-router";
import { authStore } from "../services/authStore.js";

const route = useRoute();
const router = useRouter();

const identifier = ref("");
const password = ref("");
const errorMessage = ref("");

async function handleSubmit() {
  errorMessage.value = "";
  try {
    await authStore.login(identifier.value, password.value);
    const redirect = typeof route.query.redirect === "string" ? route.query.redirect : "/dashboard";
    router.replace(redirect);
  } catch (err) {
    errorMessage.value = err.message || "Unable to sign in. Verify your credentials.";
  }
}
</script>
