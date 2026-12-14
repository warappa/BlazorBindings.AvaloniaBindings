#!/usr/bin/env bash
# Performance and memory gate of the library (see benchmarks/README.md).
#
#   benchmarks/gate.sh                      run and compare against benchmarks/baseline.json (exit 1 if worse)
#   benchmarks/gate.sh --update-baseline    run, then accept the result as the new baseline (+ benchmarks/history.jsonl)
#   benchmarks/gate.sh --ab <git-ref>       alternate this checkout and <git-ref> in one session (3 rounds): the
#                                           decisive answer for time; <git-ref>'s library with this benchmark
#   benchmarks/gate.sh --trace cpu|alloc <action> [razor|xaml]   where the time or the allocations of one action go
#   benchmarks/gate.sh --history [filter]   medians over the accepted baselines
#   benchmarks/gate.sh --dashboard          write artifacts/benchmarks/dashboard.html (history, runs, details; also
#                                           written after every run, A/B or not)
#
# Options passed through to the benchmark (before or after the mode): --samples N, --actions a,b, --trips N,
# --no-leak, --no-warm, --no-drawing, --rounds N (A/B only).
set -euo pipefail

root=$(git -C "$(dirname "$0")" rev-parse --show-toplevel)
bench="$root/benchmarks"
project="$bench/BlazorBindings.Benchmarks"
artifacts="$root/artifacts/benchmarks"
mode=gate
ref=""
trace_kind=""
trace_action=""
trace_variant=razor
history_filter=""
rounds=3
passthrough=()

while [[ $# -gt 0 ]]; do
  case "$1" in
    --update-baseline) mode=update; shift ;;
    --ab) mode=ab; ref="${2:?--ab needs a git ref}"; shift 2 ;;
    --trace)
      mode=trace; trace_kind="${2:?--trace needs cpu or alloc}"; trace_action="${3:?--trace needs an action}"; shift 3
      if [[ $# -gt 0 && "$1" != --* ]]; then trace_variant="$1"; shift; fi ;;
    --history)
      mode=history; shift
      if [[ $# -gt 0 && "$1" != --* ]]; then history_filter="$1"; shift; fi ;;
    --dashboard) mode=dashboard; shift ;;
    --rounds) rounds="$2"; shift 2 ;;
    --no-leak|--no-warm|--no-drawing) passthrough+=("$1"); shift ;;
    --samples|--actions|--trips|--warmup) passthrough+=("$1" "$2"); shift 2 ;;
    -h|--help) sed -n '2,14p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

build() { # $1: checkout root
  echo "Building the benchmark in $1 (Release, no incremental build) ..." >&2
  local output
  if ! output=$(dotnet build "$1/benchmarks/BlazorBindings.Benchmarks" -c Release --no-incremental -nologo 2>&1); then
    echo "$output" >&2
    exit 1
  fi
}

exe() { # $1: checkout root
  echo "$1/benchmarks/BlazorBindings.Benchmarks/bin/Release/net11.0/BlazorBindings.Benchmarks"
}

dashboard() {
  "$(exe "$root")" dashboard --baseline "$bench/baseline.json" --history "$bench/history.jsonl" --artifacts "$artifacts" \
    --out "$artifacts/dashboard.html"
}

stamp=$(date -u +%Y%m%d-%H%M%S)
mkdir -p "$artifacts"

case "$mode" in
  gate|update)
    build "$root"
    current="$artifacts/run-$stamp.json"
    "$(exe "$root")" run --out "$current" --artifacts "$artifacts" "${passthrough[@]}"
    echo
    status=0
    if [[ "$mode" == update ]]; then
      "$(exe "$root")" compare "$bench/baseline.json" "$current" --update-baseline "$bench/baseline.json" --history "$bench/history.jsonl" || status=$?
    else
      "$(exe "$root")" compare "$bench/baseline.json" "$current" || status=$?
    fi
    echo
    dashboard
    exit "$status"
    ;;

  ab)
    worktree=$(mktemp -d "${TMPDIR:-/tmp}/bb-bench-ab.XXXXXX")
    trap 'git -C "$root" worktree remove --force "$worktree" >/dev/null 2>&1 || true; rm -rf "$worktree"' EXIT
    git -C "$root" worktree add --detach "$worktree" "$ref" >/dev/null
    # Same benchmark source for both sides: this checkout's benchmarks/ over the other commit's library.
    rm -rf "$worktree/benchmarks"
    mkdir -p "$worktree/benchmarks"
    (cd "$bench" && git ls-files --cached --others --exclude-standard -z | xargs -0 -I{} cp --parents {} "$worktree/benchmarks/")
    build "$worktree"
    build "$root"
    base_runs=()
    head_runs=()
    for ((round = 1; round <= rounds; round++)); do
      for side in base head; do
        if [[ "$side" == base ]]; then dir="$worktree"; else dir="$root"; fi
        out="$artifacts/ab-$stamp-$side-$round.json"
        echo "Round $round/$rounds: $side" >&2
        "$(exe "$dir")" run --out "$out" --artifacts "$artifacts/ab-$side" "${passthrough[@]}" >/dev/null
        if [[ "$side" == base ]]; then base_runs+=("$out"); else head_runs+=("$out"); fi
      done
    done
    echo
    echo "A/B: base = $ref, head = working tree ($(git -C "$root" rev-parse --short HEAD))"
    status=0
    "$(exe "$root")" ab --base "$(IFS=,; echo "${base_runs[*]}")" --head "$(IFS=,; echo "${head_runs[*]}")" || status=$?
    echo
    dashboard
    exit "$status"
    ;;

  trace)
    build "$root"
    "$(exe "$root")" trace --kind "$trace_kind" --action "$trace_action" --variant "$trace_variant" --artifacts "$artifacts" "${passthrough[@]}"
    ;;

  history)
    build "$root"
    "$(exe "$root")" history "$bench/history.jsonl" ${history_filter:+--filter "$history_filter"}
    ;;

  dashboard)
    build "$root"
    dashboard
    ;;
esac
