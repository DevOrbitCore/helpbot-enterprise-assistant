"""Small GitHub REST API client for repository metadata, trees, and file contents."""

from __future__ import annotations

import base64
import json
import logging
import time
from urllib.error import HTTPError, URLError
from urllib.parse import quote
from urllib.request import Request, urlopen

logger = logging.getLogger("helpbot.codebase.github")


class GitHubError(RuntimeError):
    """Safe, user-displayable GitHub API failure."""


class GitHubClient:
    def __init__(
        self,
        owner: str,
        repo: str,
        branch: str,
        token: str = "",
        timeout: float = 20,
    ) -> None:
        self.owner = owner
        self.repo = repo
        self.branch = branch
        self._token = token
        self._timeout = timeout
        self._base_url = f"https://api.github.com/repos/{quote(owner)}/{quote(repo)}"

    def latest_commit(self) -> str:
        data = self._get(f"/commits/{quote(self.branch, safe='')}")
        sha = data.get("sha")
        if not isinstance(sha, str) or not sha:
            raise GitHubError("GitHub did not return a commit SHA for the configured branch.")
        return sha

    def repository_tree(self, commit_sha: str) -> list[dict[str, object]]:
        data = self._get(f"/git/trees/{quote(commit_sha, safe='')}?recursive=1")
        if data.get("truncated"):
            raise GitHubError(
                "GitHub returned a truncated repository tree; indexing was not advanced."
            )
        tree = data.get("tree")
        if not isinstance(tree, list):
            raise GitHubError("GitHub returned an invalid repository tree.")
        return [item for item in tree if isinstance(item, dict)]

    def read_file(self, path: str, file_sha: str) -> str:
        data = self._get(f"/git/blobs/{quote(file_sha, safe='')}")
        if data.get("encoding") != "base64" or not isinstance(data.get("content"), str):
            raise GitHubError(f"GitHub did not return base64 file content for {path}.")
        try:
            raw = base64.b64decode(data["content"], validate=False)
            return raw.decode("utf-8-sig")
        except (ValueError, UnicodeDecodeError) as exc:
            raise GitHubError(f"Could not decode source file {path} as UTF-8.") from exc

    def _get(self, endpoint: str) -> dict[str, object]:
        request = Request(
            self._base_url + endpoint,
            headers={
                "Accept": "application/vnd.github+json",
                "X-GitHub-Api-Version": "2022-11-28",
                "User-Agent": "HelpBot-Codebase-Indexer",
                **({"Authorization": f"Bearer {self._token}"} if self._token else {}),
            },
        )
        for attempt in range(2):
            try:
                with urlopen(request, timeout=self._timeout) as response:
                    payload = json.loads(response.read().decode("utf-8"))
                if not isinstance(payload, dict):
                    raise GitHubError("GitHub returned an unexpected API response.")
                return payload
            except HTTPError as exc:
                if exc.code in (403, 429) and attempt == 0:
                    retry_after = exc.headers.get("Retry-After", "")
                    remaining = exc.headers.get("X-RateLimit-Remaining")
                    reset_at = exc.headers.get("X-RateLimit-Reset", "")
                    if retry_after.isdigit():
                        wait_seconds = int(retry_after)
                    elif remaining == "0" and reset_at.isdigit():
                        wait_seconds = max(0, int(reset_at) - int(time.time()))
                    else:
                        wait_seconds = 6
                    if wait_seconds <= 5:
                        time.sleep(wait_seconds)
                        continue
                if exc.code in (401, 403):
                    raise GitHubError(
                        "GitHub authentication or API-rate-limit failure. Check GITHUB_TOKEN "
                        "and repository access."
                    ) from exc
                if exc.code == 404:
                    raise GitHubError(
                        "GitHub repository or configured branch was not found or is inaccessible."
                    ) from exc
                raise GitHubError(f"GitHub API request failed with HTTP {exc.code}.") from exc
            except (URLError, TimeoutError, OSError) as exc:
                logger.warning("GitHub request failed due to a network error.")
                raise GitHubError(
                    "Could not reach the GitHub API. Check network connectivity."
                ) from exc
            except (UnicodeDecodeError, json.JSONDecodeError) as exc:
                raise GitHubError("GitHub returned an invalid API response.") from exc
        raise GitHubError("GitHub API rate limit is temporarily exhausted.")
