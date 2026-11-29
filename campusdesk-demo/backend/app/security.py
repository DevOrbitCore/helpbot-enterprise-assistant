"""Password hashing, bearer token session management, and RBAC dependencies."""

from __future__ import annotations

import hashlib
import hmac
import secrets
from datetime import datetime, timedelta, timezone
from typing import Any, Callable

from fastapi import Depends, HTTPException, Request, status

from app.database import ERPDatabase, row_to_dict


def hash_password(password: str) -> str:
    """Hash a password using PBKDF2-HMAC-SHA256 with a random 16-byte salt."""
    salt = secrets.token_hex(16)
    iterations = 260000
    dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt.encode("utf-8"), iterations)
    return f"pbkdf2_sha256${iterations}${salt}${dk.hex()}"


def verify_password(password: str, stored_hash: str) -> bool:
    """Verify a plaintext password against a stored PBKDF2 hash in constant time."""
    try:
        algo, iter_str, salt, expected_hex = stored_hash.split("$", 3)
        if algo != "pbkdf2_sha256":
            return False
        iterations = int(iter_str)
        dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt.encode("utf-8"), iterations)
        return hmac.compare_digest(dk.hex(), expected_hex)
    except Exception:
        return False


def hash_token(raw_token: str, secret_key: str) -> str:
    return hmac.new(secret_key.encode("utf-8"), raw_token.encode("utf-8"), hashlib.sha256).hexdigest()


def create_session_token(db: ERPDatabase, user_id: int, secret_key: str, ttl_hours: int) -> str:
    raw_token = secrets.token_urlsafe(36)
    token_hash = hash_token(raw_token, secret_key)
    expires_at = (datetime.now(timezone.utc) + timedelta(hours=ttl_hours)).isoformat()
    with db.transaction() as conn:
        conn.execute(
            "INSERT INTO user_sessions (token_hash, user_id, expires_at) VALUES (?, ?, ?)",
            (token_hash, user_id, expires_at),
        )
    return raw_token


def revoke_session_token(db: ERPDatabase, raw_token: str, secret_key: str) -> None:
    token_hash = hash_token(raw_token, secret_key)
    now_iso = datetime.now(timezone.utc).isoformat()
    with db.transaction() as conn:
        conn.execute(
            "UPDATE user_sessions SET revoked_at = ? WHERE token_hash = ? AND revoked_at IS NULL",
            (now_iso, token_hash),
        )


def _extract_bearer_token(request: Request) -> str | None:
    auth_header = request.headers.get("Authorization", "")
    if auth_header.lower().startswith("bearer "):
        return auth_header[7:].strip()
    # Allow query token ONLY for PDF inline viewing / download links if needed
    q_token = request.query_params.get("token")
    if q_token:
        return q_token.strip()
    return None


def get_current_user(request: Request) -> dict[str, Any]:
    """Authenticate the incoming request and return the active user record."""
    raw_token = _extract_bearer_token(request)
    if not raw_token:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Authentication required.",
        )

    db: ERPDatabase = request.app.state.db
    secret_key: str = request.app.state.settings.secret_key
    token_hash = hash_token(raw_token, secret_key)
    now_iso = datetime.now(timezone.utc).isoformat()

    with db.transaction() as conn:
        row = conn.execute(
            """
            SELECT u.id, u.username, u.email, u.role, u.full_name, u.department_id,
                   u.is_active, d.name AS department_name, d.code AS department_code,
                   s.expires_at, s.revoked_at
            FROM user_sessions s
            JOIN users u ON u.id = s.user_id
            LEFT JOIN departments d ON d.id = u.department_id
            WHERE s.token_hash = ?
            """,
            (token_hash,),
        ).fetchone()

    if row is None or row["revoked_at"] is not None:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Invalid or expired session.",
        )

    if row["expires_at"] < now_iso:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Session has expired. Please sign in again.",
        )

    if not row["is_active"]:
        raise HTTPException(
            status_code=status.HTTP_403_FORBIDDEN,
            detail="User account is deactivated.",
        )

    user = row_to_dict(row) or {}
    user.pop("expires_at", None)
    user.pop("revoked_at", None)
    user["_raw_token"] = raw_token
    return user


def require_roles(*allowed_roles: str) -> Callable[..., dict[str, Any]]:
    """FastAPI dependency enforcing backend Role-Based Access Control (RBAC)."""
    allowed = set(allowed_roles)

    def _checker(current_user: dict[str, Any] = Depends(get_current_user)) -> dict[str, Any]:
        if current_user["role"] not in allowed:
            raise HTTPException(
                status_code=status.HTTP_403_FORBIDDEN,
                detail=f"Access denied. Permitted roles: {', '.join(sorted(allowed))}.",
            )
        return current_user

    return _checker
