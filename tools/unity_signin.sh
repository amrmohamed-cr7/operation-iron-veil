#!/usr/bin/env bash
# Signs the runner into the Unity account that owns the Personal licence.
# The CLI prints a one-time app-linking URL; a human opens it in a browser.
# Each attempt gets a fresh channel so a late click cannot land on a dead one.
set -uo pipefail

ATTEMPTS="${1:-4}"

echo "== current auth state"
unity auth status --format json 2>&1 | head -5 || true

for attempt in $(seq 1 "$ATTEMPTS"); do
  echo "== sign-in attempt $attempt"
  rm -f /tmp/login.log

  ( timeout 300 unity auth login --insecure-storage > /tmp/login.log 2>&1 ) &
  login_pid=$!

  posted=0
  for _ in $(seq 1 130); do
    if [ "$posted" -eq 0 ]; then
      url=$(grep -o 'https://services.api.unity.com/app-linking[^ ]*' /tmp/login.log | head -1)
      if [ -n "$url" ]; then
        echo "sign-in url: $url"
        gh issue comment 1 --repo "$GITHUB_REPOSITORY" --body "$url" || true
        posted=1
      fi
    fi

    if unity auth status --format json 2>/dev/null | grep -q '"loggedIn": *true'; then
      echo "SIGNED IN on attempt $attempt"
      wait "$login_pid" 2>/dev/null || true
      exit 0
    fi

    if [ "$posted" -eq 1 ] && ! kill -0 "$login_pid" 2>/dev/null; then
      if unity auth status --format json 2>/dev/null | grep -q '"loggedIn": *true'; then
        echo "SIGNED IN on attempt $attempt"
        exit 0
      fi
      echo "login process exited without a session"
      echo "--- login.log"; cat /tmp/login.log || true
      break
    fi

    sleep 2
  done

  echo "--- login.log at end of attempt $attempt"
  cat /tmp/login.log || true
  kill "$login_pid" 2>/dev/null || true
  wait "$login_pid" 2>/dev/null || true
  sleep 2
done

echo "SIGN-IN FAILED"
exit 1
