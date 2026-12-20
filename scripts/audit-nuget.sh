#!/usr/bin/env bash
# Fail CI when any direct or transitive NuGet package is reported vulnerable.
set -Eeuo pipefail

audit_project() {
  local project="$1"
  local output
  if ! output="$(dotnet list "$project" package --vulnerable --include-transitive 2>&1)"; then
    printf '%s\n' "$output"
    echo "NuGet vulnerability audit command failed for $project." >&2
    return 1
  fi
  printf '%s\n' "$output"
  if grep -Eiq 'has the following vulnerable packages|NU190[1-5]' <<<"$output"; then
    echo "Vulnerable NuGet packages were reported for $project." >&2
    return 1
  fi
}

audit_project LetterVault.csproj
audit_project tests/LetterVault.Tests/LetterVault.Tests.csproj
echo "NuGet vulnerability audit passed: no vulnerable direct or transitive packages reported."
