"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest, buildLibraryPdfUrl } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { LibraryBookItem } from "@/types/erp";

export function LibraryView() {
  const { user } = useAuth();
  const role = user?.role || "student";
  const canManage = role === "hod" || role === "professor";

  const [books, setBooks] = useState<LibraryBookItem[]>([]);
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  const [viewingBook, setViewingBook] = useState<LibraryBookItem | null>(null);

  const loadBooks = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const qs = search.trim() ? `?search=${encodeURIComponent(search.trim())}` : "";
      setBooks(await apiRequest<LibraryBookItem[]>(`/api/library${qs}`));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load library catalog.");
    } finally {
      setLoading(false);
    }
  }, [search]);

  useEffect(() => {
    void loadBooks();
  }, [loadBooks]);

  function canManageBook(b: LibraryBookItem) {
    if (role === "hod") return true;
    if (role === "professor") return b.uploaded_by === user?.id;
    return false;
  }

  async function deleteBook(b: LibraryBookItem) {
    if (!window.confirm(`Delete "${b.title}" from the library?`)) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/library/${b.id}`, { method: "DELETE" });
      setSuccessMsg(`Removed "${b.title}".`);
      await loadBooks();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Delete failed.");
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>Academic Library &amp; Study Materials</h3>
            <p className="card-subtitle">
              {canManage ? "Upload, update, or remove PDF study materials." : "Read-only access to departmental PDF books and guides."}
            </p>
          </div>
          <div className="toolbar">
            <input
              type="search"
              className="erp-input"
              style={{ width: 210 }}
              placeholder="Search title or subject..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
            {canManage && <Link className="btn btn-primary" href="/library/upload">Upload PDF</Link>}
          </div>
        </div>

        {loading ? (
          <div className="empty-state">Loading library materials...</div>
        ) : books.length === 0 ? (
          <div className="empty-state">No library materials found.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Book / Document Title</th>
                  <th>Subject</th>
                  <th>Uploaded By</th>
                  <th>Date</th>
                  <th className="col-action">Actions</th>
                </tr>
              </thead>
              <tbody>
                {books.map((b) => (
                  <tr key={b.id}>
                    <td>
                      <div className="cell-primary">{b.title}</div>
                      <div className="muted" style={{ fontSize: 12 }}>{b.description || b.file_name}</div>
                    </td>
                    <td><span className="erp-badge erp-badge-info">{b.subject}</span></td>
                    <td>{b.uploaded_by_name}</td>
                    <td className="cell-nowrap">{(b.created_at || "").slice(0, 10)}</td>
                    <td className="col-action">
                      <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                        <button type="button" className="btn btn-sm btn-primary" onClick={() => setViewingBook(b)}>View PDF</button>
                        <a className="btn btn-sm" href={buildLibraryPdfUrl(b.id, true)}>Download</a>
                        {canManageBook(b) && (
                          <>
                            <Link className="btn btn-sm" href={`/library/${b.id}/edit`}>Edit</Link>
                            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => deleteBook(b)}>Delete</button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {viewingBook && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-label={viewingBook.title}>
          <div className="modal-card">
            <div className="modal-header">
              <div>
                <strong>{viewingBook.title}</strong>
                <span className="muted" style={{ marginLeft: 8, fontSize: 12 }}>{viewingBook.file_name}</span>
              </div>
              <div className="toolbar">
                <a className="btn btn-sm" href={buildLibraryPdfUrl(viewingBook.id, true)}>Download PDF</a>
                <button type="button" className="btn btn-sm btn-primary" onClick={() => setViewingBook(null)}>Close</button>
              </div>
            </div>
            <div className="modal-body">
              <iframe className="pdf-frame" src={buildLibraryPdfUrl(viewingBook.id, false)} title={viewingBook.title} />
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
