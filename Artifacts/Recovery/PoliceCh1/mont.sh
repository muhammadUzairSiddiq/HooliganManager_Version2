#!/bin/bash
# mont.sh <out> <state>... : stack pose sheets (padded to 1100x440) into ../<out>.png at 62%
cd "D:/Holligan Manager Version 2/HooliganManager_Version2/Artifacts/Recovery/PoliceCh1/poses"
out=$1; shift; args=(); f=""; n=0
for c in "$@"; do args+=(-i "$c.png"); f="$f[$n:v]pad=1100:440:0:0[v$n];"; n=$((n+1)); done
ins=""; for i in $(seq 0 $((n-1))); do ins="$ins[v$i]"; done
ffmpeg -loglevel error -y "${args[@]}" -filter_complex "${f}${ins}vstack=inputs=$n,scale=iw*0.62:-1" "../$out.png"
