"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { apiRequest } from "@/services/apiClient";
import type { LibraryBookItem } from "@/types/erp";

export function LibraryFormView({ bookId }: { bookId?: number }) {
  const router = useRouter();
  const isEdit = Boolean(bookId);

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [form, setForm] = useState({ title: "", subject: "", description: "" });

  useEffect(() => {
    if (!isEdit || !bookId) return;
    apiRequest<LibraryBookItem[]>("/api/library")
      .then((books) => {
        const found = books.find((b) => b.id === bookId);
        if (found) setForm({ title: found.title, subject: found.subject, description: found.description });
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Could not load book metadata."));
  }, [bookId, isEdit]);

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError("");
    try {
      if (isEdit && bookId) {
        await apiRequest(`/api/library/${bookId}`, { method: "PUT", body: JSON.stringify(form) });
      } else {
        if (!selectedFile) {
          setError("Please select a PDF file to upload.");
          setSaving(false);
          return;
        }
        const fd = new FormData();
        fd.append("title", form.title);
        fd.append("subject", form.subject);
        fd.append("description", form.description);
        fd.append("file", selectedFile);
        await apiRequest("/api/library", { method: "POST", body: fd });
      }
      router.push("/library");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to save library material.");
    } finally {
      setSaving(false);
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>{isEdit ? "Edit Library Material" : "Upload PDF Study Material"}</h3>
            <p className="card-subtitle">Only validated PDF files (.pdf) are accepted in the Academic Library.</p>
          </div>
        </div>
        <form onSubmit={handleSave}>
          <div className="erp-form-grid">
            <label className="erp-field"><span className="erp-field-label">Book / Material Title *</span><input className="erp-input" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} required /></label>
            <label className="erp-field"><span className="erp-field-label">Subject / Category *</span><input className="erp-input" value={form.subject} onChange={(e) => setForm({ ...form, subject: e.target.value })} placeholder="e.g. Algorithms, Systems" required /></label>
            <label className="erp-field full-span"><span className="erp-field-label">Description</span><textarea className="erp-textarea" value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></label>
            {!isEdit && (
              <label className="erp-field full-span">
                <span className="erp-field-label">PDF Document (.pdf) *</span>
                <input type="file" accept="application/pdf,.pdf" className="erp-input" required onChange={(e) => setSelectedFile(e.target.files?.[0] || null)} />
              </label>
            )}
          </div>
          <div className="erp-form-actions">
            <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? "Saving..." : isEdit ? "Update Material" : "Upload PDF"}</button>
            <Link className="btn" href="/library">Cancel</Link>
          </div>
        </form>
      </section>
    </div>
  );
}
