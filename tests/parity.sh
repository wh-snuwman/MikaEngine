#!/bin/bash
# 즉시 실행기와 컴파일된 게임이 틱마다 같은 상태인지 비교한다.  parity.sh engine_test.exe 임시폴더
cd "$(dirname "$0")/.."
export MIKA_PATH="$(cygpath -m "$PWD/src")"
TOOL="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
OUT="$(cygpath -m "$2")"
one() {
    local name="$1" out="$2/$3"
    (cd "$name" && mika build main.mika -o "$out.exe") > "$out.log" 2>&1 || { echo "빌드 실패: $name"; tail -3 "$out.log"; return 1; }
    timeout 40 "$TOOL" --dump "$name" 700 > "$out.fast.txt" 2>&1
    (cd "$2" && timeout 40 "$out.exe" --dump 700 > "$out.built.txt" 2>&1)
    if cmp -s "$out.fast.txt" "$out.built.txt" && [ "$(wc -l < "$out.fast.txt")" -ge 700 ]; then echo "같음: $name"; else
        echo "다름: $name"; diff "$out.fast.txt" "$out.built.txt" | head -${LINES_SHOWN:-4} | cut -c1-900; return 1; fi
}

fail=0; pids=()
one "tests/parity" "$OUT" p1 & pids+=($!)
one "samples/점프 게임" "$OUT" p2 & pids+=($!)
one "samples/별 받기" "$OUT" p3 & pids+=($!)
one "samples/벽돌 깨기" "$OUT" p4 & pids+=($!)
for p in "${pids[@]}"; do wait $p || fail=1; done
rm -f tests/parity/main.o samples/*/main.o
exit $fail
