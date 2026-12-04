"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import type { ProfileRecord } from "@/types/erp";

export function ProfileEditView() {
  const router = useRouter();
  const [profile, setProfile] = useState<ProfileRecord | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [form, setForm] = useState({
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

  useEffect(() => {
    apiRequest<ProfileRecord>("/api/profiles/me")
      .then((data) => {
        setProfile(data);
        setForm({
          full_name: data.full_name || "",
          phone: data.phone || "",
          photo_url: data.photo_url || "",
          address: data.address || "",
          program: data.program || "",
          academic_year: data.academic_year || "",
          guardian_contact: data.guardian_contact || "",
          designation: data.designation || "",
          office_location: data.office_location || "",
          qualification: data.qualification || "",
          specialization: data.specialization || "",
          bio: data.bio || "",
        });
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Could not load profile."))
      .finally(() => setLoading(false));
  }, []);

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    try {
      await apiRequest("/api/profiles/me", { method: "PUT", body: JSON.stringify(form) });
      router.push("/profile");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to update profile.");
    } finally {
      setSaving(false);
    }
  }

  if (loading) return <div className="card"><p className="muted">Loading profile form...</p></div>;

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {profile && !profile.is_editable ? (
        <section className="card">
          <div className="card-header"><h3>Profile Locked</h3></div>
          <p className="muted">Your profile is currently <strong>{profile.status}</strong> and cannot be modified.</p>
          <Link className="btn" href="/profile">Back to Profile</Link>
        </section>
      ) : profile ? (
        <section className="card">
          <div className="card-header">
            <div>
              <h3>Edit {profile.profile_type === "student" ? "Student" : "Professor"} Profile</h3>
              <p className="card-subtitle">Update your permitted profile fields, then save and submit to the office.</p>
            </div>
          </div>
          <form onSubmit={handleSave}>
            <div className="erp-form-grid">
              <label className="erp-field">
                <span className="erp-field-label">Full Name</span>
                <input className="erp-input" value={form.full_name} onChange={(e) => setForm({ ...form, full_name: e.target.value })} required />
              </label>
              <label className="erp-field">
                <span className="erp-field-label">Phone Number</span>
                <input className="erp-input" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
              </label>
              {profile.profile_type === "student" ? (
                <>
                  <label className="erp-field"><span className="erp-field-label">Course / Program</span><input className="erp-input" value={form.program} onChange={(e) => setForm({ ...form, program: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Academic Year</span><input className="erp-input" value={form.academic_year} onChange={(e) => setForm({ ...form, academic_year: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Guardian Contact</span><input className="erp-input" value={form.guardian_contact} onChange={(e) => setForm({ ...form, guardian_contact: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Profile Photo URL</span><input className="erp-input" value={form.photo_url} onChange={(e) => setForm({ ...form, photo_url: e.target.value })} /></label>
                  <label className="erp-field full-span"><span className="erp-field-label">Residential Address</span><input className="erp-input" value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })} /></label>
                </>
              ) : (
                <>
                  <label className="erp-field"><span className="erp-field-label">Designation</span><input className="erp-input" value={form.designation} onChange={(e) => setForm({ ...form, designation: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Office Location</span><input className="erp-input" value={form.office_location} onChange={(e) => setForm({ ...form, office_location: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Qualification</span><input className="erp-input" value={form.qualification} onChange={(e) => setForm({ ...form, qualification: e.target.value })} /></label>
                  <label className="erp-field"><span className="erp-field-label">Specialization</span><input className="erp-input" value={form.specialization} onChange={(e) => setForm({ ...form, specialization: e.target.value })} /></label>
                </>
              )}
              <label className="erp-field full-span">
                <span className="erp-field-label">Bio / Notes</span>
                <textarea className="erp-textarea" value={form.bio} onChange={(e) => setForm({ ...form, bio: e.target.value })} />
              </label>
            </div>
            <div className="erp-form-actions">
              <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : "Save Profile Changes"}</button>
              <Link className="btn" href="/profile">Cancel</Link>
            </div>
          </form>
        </section>
      ) : null}
    </div>
  );
}
