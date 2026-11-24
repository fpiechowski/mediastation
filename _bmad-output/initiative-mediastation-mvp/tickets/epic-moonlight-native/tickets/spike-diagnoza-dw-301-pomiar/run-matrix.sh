#!/bin/bash
# DW-301 / ticket 10.8 measurement driver. Usage: run-matrix.sh <cell>...  (cells: M0 M1a M1b M2a M2b M3a M3b M4 M5 M6 M7 M8 M1x)
# Run from bash inside the repository. The dotnet test failure count reads the Polish console output of this machine (informative only; a run counts as
# failed by its exit code). A run whose tests were all skipped (SkipWithoutDesktop, a locked session) exits 0: check the log before counting it.
cd "$(git rev-parse --show-toplevel)" || exit 1
D="$TEMP/dw301"; mkdir -p "$D/logs"
SUMMARY="$D/summary.tsv"
APP=tests/MediaStation.App.Tests
SUBJ="ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"
LOADFLAG="$D/load.flag"
unset MEDIASTATION_DW301_RUNS MEDIASTATION_DW301_OUT MEDIASTATION_DW301_GAP_MS MEDIASTATION_DW301_HOOK MEDIASTATION_DW301_WARMUP MEDIASTATION_DW301_SETTLE_MS MEDIASTATION_DW301_SECOND_THREAD MEDIASTATION_DW301_CELL

load_start() { touch "$LOADFLAG"; ( while [ -f "$LOADFLAG" ]; do dotnet test tests/MediaStation.Core.Tests --no-build >/dev/null 2>&1; done ) & LOADPID=$!; sleep 5; }
load_stop() { rm -f "$LOADFLAG"; wait "$LOADPID" 2>/dev/null; }

# run_dotnet <cell> <runs> <label> <dotnet test args...>: one dotnet test per run, log each, count failures
run_dotnet() {
  local cell=$1 runs=$2; shift 2
  local fails=0 i
  for i in $(seq 1 "$runs"); do
    local f="$D/logs/$cell-$i.txt"
    dotnet test "$@" --output Detailed > "$f" 2>&1
    local rc=$?
    local failed; failed=$(grep -c "^zakończone niepowodzeniem MediaStation" "$f")
    local total; total=$(grep -E "^\s+suma:" "$f" | head -1 | tr -s ' ')
    local subj; subj=$(grep -E "^(zakończone powodzeniem|zakończone niepowodzeniem) MediaStation.*A_burst_of_keys" "$f" | head -1 | cut -c1-40)
    if [ "$rc" != 0 ]; then fails=$((fails+1)); fi
    echo "$(date +%T) $cell run $i rc=$rc failedTests=$failed $total subject=[$subj]" >> "$D/progress.log"
  done
  printf "%s\t%s\t%s\n" "$cell" "$runs" "$fails" >> "$SUMMARY"
}

# run_measure <cell> <runs> [ENV=VAL...]
run_measure() {
  local cell=$1 runs=$2; shift 2
  local out="$D/$cell.jsonl"; rm -f "$out"
  env "$@" MEDIASTATION_DW301_RUNS="$runs" MEDIASTATION_DW301_OUT="$out" MEDIASTATION_DW301_CELL="$cell" \
    dotnet test $APP --no-build --filter "FullyQualifiedName~Dw301_burst_measurement_opt_in" > "$D/logs/$cell.txt" 2>&1
  local rc=$?
  [ -f "$out" ] || : > "$out"
  local n bad; n=$(wc -l < "$out"); bad=$(grep -c '"ok":false' "$out")
  local note=""; if [ "$rc" != 0 ] || [ "$n" != "$runs" ]; then note=" MISMATCH(rc=$rc, expected $runs lines)"; fi
  echo "$(date +%T) $cell lines=$n notOk=$bad$note" >> "$D/progress.log"
  printf "%s\t%s\t%s\n" "$cell" "$n" "$bad" >> "$SUMMARY"
}

for cell in "$@"; do
  echo "$(date +%T) START $cell" >> "$D/progress.log"
  case $cell in
    M0)  run_dotnet M0 5 ;;                                                   # full dotnet test (solution)
    M1a) run_dotnet M1a 10 $APP --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests" ;;
    M1b) load_start; run_dotnet M1b 10 $APP --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"; load_stop ;;
    M1x) load_start; run_dotnet M1x 20 $APP --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"; load_stop ;;
    M2a) run_dotnet M2a 30 $APP --no-build --filter "FullyQualifiedName~$SUBJ" ;;
    M2b) load_start; run_dotnet M2b 30 $APP --no-build --filter "FullyQualifiedName~$SUBJ"; load_stop ;;
    M3a) run_measure M3a 50 ;;
    M3b) load_start; run_measure M3b 50; load_stop ;;
    M4)  load_start; run_measure M4 50 MEDIASTATION_DW301_HOOK=1; load_stop ;;
    M5)  load_start; run_measure M5 50 MEDIASTATION_DW301_HOOK=1 MEDIASTATION_DW301_WARMUP=1; load_stop ;;
    M6)  load_start
         for g in 0 2 20 40; do
           run_measure "M6-gap$g-cold" 30 MEDIASTATION_DW301_HOOK=1 MEDIASTATION_DW301_GAP_MS=$g
           run_measure "M6-gap$g-warm" 30 MEDIASTATION_DW301_HOOK=1 MEDIASTATION_DW301_WARMUP=1 MEDIASTATION_DW301_GAP_MS=$g
         done; load_stop ;;
    M7)  load_start; run_measure M7 30 MEDIASTATION_DW301_HOOK=1 MEDIASTATION_DW301_SECOND_THREAD=1; load_stop ;;
    M8)  load_start; run_measure M8 30 MEDIASTATION_DW301_HOOK=1 MEDIASTATION_DW301_SETTLE_MS=3000; load_stop ;;
  esac
  echo "$(date +%T) END $cell" >> "$D/progress.log"
done
echo "$(date +%T) ALL DONE" >> "$D/progress.log"
