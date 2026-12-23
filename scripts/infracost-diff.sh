#!/usr/bin/env bash
# The cost of the test server now against the tree of an earlier commit (Slice 44, AC-44.15). Called by
# .github/workflows/infracost.yml with the earlier commit checked out in the folder given as the only argument.
# Prices the regular (not Spot) VM, so the number is an upper bound: the Spot VM the workflow makes by default is cheaper. Needs INFRACOST_API_KEY; no Azure sign-in.
set -euo pipefail

before=${1:?folder of the earlier commit}
project=deploy/terraform/test-server
vars=infracost.tfvars
out=${RUNNER_TEMP:-/tmp}

# The earlier commit may not have the file yet (the first run after it was added), so the current one is used for both.
cp "$project/$vars" "$before/$project/$vars"

# Each tree is priced from its own root with the same relative path, so both projects get the same name and
# `diff --compare-to` matches them (a different path would show everything as new). The file() paths in the var file are
# relative to the project folder, which holds the same test fixtures in both trees.
out=$(cd "$out" && pwd)
(cd "$before" && infracost breakdown --path "$project" --terraform-var-file "$vars" --format json --out-file "$out/infracost-before.json")
infracost diff --path "$project" --terraform-var-file "$vars" --compare-to "$out/infracost-before.json" --format json --out-file "$out/infracost-diff.json"
infracost output --path "$out/infracost-diff.json" --format github-comment --out-file "$out/infracost-comment.md"

{
  echo "### Infracost: test server"
  echo "The VM is priced at the regular rate, an upper bound: the Spot VM the workflow makes by default is cheaper."
  echo
  cat "$out/infracost-comment.md"
} >> "${GITHUB_STEP_SUMMARY:-/dev/stdout}"
