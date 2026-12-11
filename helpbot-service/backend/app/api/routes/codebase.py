"""Authenticated codebase status, search, sync, and GitHub webhook endpoints."""

from __future__ import annotations

import hashlib
import hmac
import json

from fastapi import APIRouter, Depends, Header, HTTPException, Query, Request, status

from app.adapters.identity import AuthenticatedActor
from app.api.dependencies import get_current_actor
from app.codebase_intelligence.github_connector import GitHubError
from app.codebase_intelligence.incremental_sync import CodebaseService

router = APIRouter(prefix="/api/codebase", tags=["codebase"])
MANAGEMENT_ROLES = {"admin", "owner", "hod"}


def _service(request: Request) -> CodebaseService:
    return request.app.state.codebase_service


def _require_manager(actor: AuthenticatedActor) -> None:
    if actor.role.lower() not in MANAGEMENT_ROLES:
        raise HTTPException(
            status_code=403, detail="Codebase management requires an administrator."
        )


@router.get("/status")
def codebase_status(
    request: Request,
    _actor: AuthenticatedActor = Depends(get_current_actor),
) -> dict[str, object]:
    return _service(request).status()


@router.get("/structure")
def codebase_structure(
    request: Request,
    _actor: AuthenticatedActor = Depends(get_current_actor),
) -> dict[str, object]:
    return _service(request).index.structure()


@router.get("/files")
def codebase_files(
    request: Request,
    limit: int = Query(default=200, ge=1, le=1000),
    offset: int = Query(default=0, ge=0),
    _actor: AuthenticatedActor = Depends(get_current_actor),
) -> list[dict[str, object]]:
    return _service(request).index.list_files(limit=limit, offset=offset)


@router.get("/search")
def codebase_search(
    request: Request,
    q: str = Query(min_length=2, max_length=500),
    limit: int = Query(default=8, ge=1, le=30),
    _actor: AuthenticatedActor = Depends(get_current_actor),
) -> list[dict[str, object]]:
    return _service(request).search(q, limit=limit)


@router.post("/sync", status_code=status.HTTP_202_ACCEPTED)
def request_codebase_sync(
    request: Request,
    actor: AuthenticatedActor = Depends(get_current_actor),
) -> dict[str, str]:
    _require_manager(actor)
    try:
        result = _service(request).submit_sync()
    except GitHubError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc
    return {"status": result}


@router.post("/webhook", status_code=status.HTTP_202_ACCEPTED)
async def github_push_webhook(
    request: Request,
    x_hub_signature_256: str = Header(default=""),
    x_github_event: str = Header(default=""),
) -> dict[str, str | bool]:
    service = _service(request)
    secret = request.app.state.settings.codebase_webhook_secret
    if not secret:
        raise HTTPException(
            status_code=503, detail="GitHub webhook synchronization is not configured."
        )
    body = await request.body()
    if len(body) > 1_000_000:
        raise HTTPException(status_code=413, detail="Webhook payload exceeds the 1 MB limit.")
    expected = "sha256=" + hmac.new(secret.encode(), body, hashlib.sha256).hexdigest()
    if not hmac.compare_digest(expected, x_hub_signature_256):
        raise HTTPException(status_code=401, detail="Invalid GitHub webhook signature.")
    if x_github_event != "push":
        return {"accepted": False, "status": "ignored"}
    try:
        payload = json.loads(body)
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=400, detail="Webhook body is not valid JSON.") from exc
    if not isinstance(payload, dict):
        raise HTTPException(status_code=400, detail="Webhook payload must be a JSON object.")
    repository = payload.get("repository")
    configured_repository = (
        f"{request.app.state.settings.github_owner}/{request.app.state.settings.github_repo}"
    ).lower()
    if (
        not isinstance(repository, dict)
        or str(repository.get("full_name", "")).lower() != configured_repository
    ):
        return {"accepted": False, "status": "repository_ignored"}
    expected_ref = f"refs/heads/{request.app.state.settings.github_branch}"
    if payload.get("ref") != expected_ref:
        return {"accepted": False, "status": "branch_ignored"}
    try:
        result = service.submit_sync()
    except GitHubError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc
    return {"accepted": True, "status": result}
