"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiRequest } from "@/services/apiClient";
import { useAuth } from "@/hooks/useAuth";
import type { UserListItem } from "@/types/erp";

export function UsersView() {
  const { user: currentUser } = useAuth();
  const [users, setUsers] = useState<UserListItem[]>([]);
  const [search, setSearch] = useState("");
  const [roleFilter, setRoleFilter] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");

  const loadUsers = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const params = new URLSearchParams();
      if (roleFilter) params.set("role", roleFilter);
      if (search.trim()) params.set("search", search.trim());
      const qs = params.toString() ? `?${params.toString()}` : "";
      setUsers(await apiRequest<UserListItem[]>(`/api/users${qs}`));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load users.");
    } finally {
      setLoading(false);
    }
  }, [roleFilter, search]);

  useEffect(() => {
    void loadUsers();
  }, [loadUsers]);

  async function toggleActive(u: UserListItem) {
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/users/${u.id}`, {
        method: "PUT",
        body: JSON.stringify({ is_active: !u.is_active }),
      });
      setSuccessMsg(`Account "${u.username}" is now ${!u.is_active ? "Active" : "Inactive"}.`);
      await loadUsers();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not update account status.");
    }
  }

  async function deleteUser(u: UserListItem) {
    if (!window.confirm(`Delete account "${u.full_name}" (${u.username})?`)) return;
    setError("");
    setSuccessMsg("");
    try {
      await apiRequest(`/api/users/${u.id}`, { method: "DELETE" });
      setSuccessMsg(`Deleted account "${u.username}".`);
      await loadUsers();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not delete account.");
    }
  }

  return (
    <div>
      {error && <div className="notice-box danger">{error}</div>}
      {successMsg && <div className="notice-box success">{successMsg}</div>}
      <section className="card">
        <div className="card-header">
          <div>
            <h3>User Accounts Directory</h3>
            <p className="card-subtitle">Manage student, professor, and administrative accounts.</p>
          </div>
          <div className="toolbar">
            <input
              type="search"
              className="erp-input"
              style={{ width: 210 }}
              placeholder="Search name, email, username..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
            <select className="erp-select" style={{ width: 150 }} value={roleFilter} onChange={(e) => setRoleFilter(e.target.value)}>
              <option value="">All Roles</option>
              <option value="student">Students</option>
              <option value="professor">Professors</option>
              <option value="hod">HOD</option>
            </select>
            <Link className="btn btn-primary" href="/users/new">Add User</Link>
          </div>
        </div>

        {loading ? (
          <div className="empty-state">Loading user accounts...</div>
        ) : users.length === 0 ? (
          <div className="empty-state">No user accounts match your filter.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Full Name</th>
                  <th>Username / Email</th>
                  <th>Role</th>
                  <th>Department</th>
                  <th>Profile</th>
                  <th>Account</th>
                  <th className="col-action">Actions</th>
                </tr>
              </thead>
              <tbody>
                {users.map((u) => (
                  <tr key={u.id}>
                    <td>{u.member_code ? <span className="erp-code-pill">{u.member_code}</span> : "—"}</td>
                    <td className="cell-primary">{u.full_name}</td>
                    <td>
                      <div><code>{u.username}</code></div>
                      <div className="muted" style={{ fontSize: 12 }}>{u.email}</div>
                    </td>
                    <td style={{ textTransform: "capitalize" }}>{u.role}</td>
                    <td>{u.department_name || "—"}</td>
                    <td><span className="erp-badge erp-badge-neutral">{u.profile_status}</span></td>
                    <td>
                      <span className={`erp-badge ${u.is_active ? "erp-badge-success" : "erp-badge-danger"}`}>
                        {u.is_active ? "Active" : "Inactive"}
                      </span>
                    </td>
                    <td className="col-action">
                      <div className="toolbar" style={{ justifyContent: "flex-end" }}>
                        <Link className="btn btn-sm" href={`/users/${u.id}/edit`}>Edit</Link>
                        {u.id !== currentUser?.id && (
                          <>
                            <button type="button" className="btn btn-sm" onClick={() => toggleActive(u)}>
                              {u.is_active ? "Deactivate" : "Activate"}
                            </button>
                            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={() => deleteUser(u)}>
                              Delete
                            </button>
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
    </div>
  );
}
