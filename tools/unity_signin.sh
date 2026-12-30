#!/usr/bin/env bash
# Signs the runner into the Unity account that owns the Personal licence.
# The CLI prints a one-time app-linking URL; a human opens it in a browser.
#
# The wait loop deliberately does NOT poll "unity auth status" in a tight loop: each
# invocation opens the CLI credential store, which can race the login process that is
# trying to write the new session. Instead we wait for the login process to exit and
# then read the state once.
set -uo pipefail

ATTEMPTS="${1:-3}"

echo "== current auth state"
timeout 30 unity auth status --format json > /tmp/auth_before.json 2>&1 || true
head -8 /tmp/auth_before.json 2>/dev/null || echo "auth status unavailable"

for attempt in $(seq 1 "$ATTEMPTS"); do
  echo "== sign-in attempt $attempt"
  rm -f /tmp/login.log

  ( timeout 420 unity auth login --insecure-storage > /tmp/login.log 2>&1 ) &
  login_pid=$!

  posted=0
  waited=0
  while kill -0 "$login_pid" 2>/dev/null; do
    if [ "$posted" -eq 0 ]; then
      url=$(grep -o 'https://services.api.unity.com/app-linking[^ ]*' /tmp/login.log | head -1)
      if [ -n "$url" ]; then
        echo "sign-in url: $url"
        # The approval link is useless unless it reaches the agent, so try gh and then the
        # REST API directly: a silently failed comment costs a whole five-minute sign-in window.
        if ! gh issue comment 1 --repo "$GITHUB_REPOSITORY" --body "$url" 2>/tmp/gh_err.txt; then
          echo "gh comment failed: $(cat /tmp/gh_err.txt 2>/dev/null)"
          curl -sS -X POST \
            -H "Authorization: Bearer ${GH_TOKEN}" \
            -H "Accept: application/vnd.github+json" \
            "https://api.github.com/repos/${GITHUB_REPOSITORY}/issues/1/comments" \
            -d "{\"body\":\"$url\"}" | head -c 400
          echo
        fi
        posted=1
      fi
    fi
    sleep 3
    waited=$((waited + 3))
    if [ "$waited" -ge 420 ]; then
      echo "wait window elapsed"
      break
    fi
  done

  wait "$login_pid" 2>/dev/null || true

  echo "--- login.log"
  cat /tmp/login.log || true
  echo "--- auth state after attempt $attempt"
  timeout 30 unity auth status --format json 2>&1 | head -8 || echo "auth status unavailable"

  timeout 30 unity auth status > /tmp/auth_plain.txt 2>&1 || true
  if grep -qi "signed in as" /tmp/auth_plain.txt 2>/dev/null; then
    echo "SIGNED IN on attempt $attempt"
    exit 0
  fi

  echo "attempt $attempt did not produce a session"
  sleep 2
done

echo "SIGN-IN FAILED"
exit 1
