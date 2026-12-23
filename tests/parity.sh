#!/bin/bash
# 즉시 실행기와 컴파일된 게임이 틱마다 같은 상태인지 비교한다.  parity.sh engine_test.exe 임시폴더
cd "$(dirname "$0")/.."
export MIKA_PATH="$(cygpath -m "$PWD/src")"
ROOT="$(cygpath -m "$PWD")"
TOOL="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
OUT="$(cygpath -m "$2")"
one() {
    local name="$1" out="$2/$3"
    (cd "$name" && mika build main.mika -o "$out.exe") > "$out.log" 2>&1 || { echo "빌드 실패: $name"; tail -3 "$out.log"; return 1; }
    (cd "$2" && timeout 40 "$TOOL" --dump "$ROOT/$name" 700 > "$out.fast.txt" 2>&1)
    (cd "$2" && timeout 40 "$out.exe" --dump 700 > "$out.built.txt" 2>&1)
    if cmp -s "$out.fast.txt" "$out.built.txt" && [ "$(wc -l < "$out.fast.txt")" -ge 700 ]; then echo "같음: $name"; else
        echo "다름: $name"; diff "$out.fast.txt" "$out.built.txt" | head -${LINES_SHOWN:-4} | cut -c1-900; return 1; fi
}

# 문법을 두루 쓴 프로젝트를 블록으로 읽어 다시 쓴 코드가 원본과 똑같이 움직이는지 본다
again() {
    local out="$OUT/lang" say
    rm -rf "$out"
    say="$("$TOOL" --rewrite tests/language "$out" 2>&1)"
    [ -z "$say" ] || { echo "문법: $say" | head -8; return 1; }
    cp tests/language/main.mika "$out/main.mika"
    (cd tests/language && mika build main.mika -o "$OUT/l1.exe") > "$OUT/l1.log" 2>&1 & local a=$!
    (cd "$out" && mika build main.mika -o "$OUT/l2.exe") > "$OUT/l2.log" 2>&1 & local b=$!
    wait $a || { echo "문법 원본 빌드 실패"; tail -3 "$OUT/l1.log"; return 1; }
    wait $b || { echo "문법 다시 쓴 코드 빌드 실패"; tail -3 "$OUT/l2.log"; return 1; }
    (cd "$OUT" && timeout 40 ./l1.exe --dump 120 > l1.txt 2>&1; timeout 40 ./l2.exe --dump 120 > l2.txt 2>&1)
    if cmp -s "$OUT/l1.txt" "$OUT/l2.txt" && [ "$(wc -l < "$OUT/l1.txt")" -ge 140 ]; then echo "같음: 문법"; else
        echo "다름: 문법"; tail -3 "$OUT/l1.txt" | cut -c1-300; diff "$OUT/l1.txt" "$OUT/l2.txt" | head -6 | cut -c1-400; return 1; fi
}

fail=0; pids=()
again & pids+=($!)
one "tests/parity" "$OUT" p1 & pids+=($!)
one "tests/features" "$OUT" p5 & pids+=($!)
one "tests/space" "$OUT" p6 & pids+=($!)
one "samples/3D 섬 건너기" "$OUT" p7 & pids+=($!)
one "samples/점프 게임" "$OUT" p2 & pids+=($!)
one "samples/별 받기" "$OUT" p3 & pids+=($!)
one "samples/벽돌 깨기" "$OUT" p4 & pids+=($!)
for p in "${pids[@]}"; do wait $p || fail=1; done
rm -f tests/parity/main.o tests/language/main.o tests/features/main.o tests/space/main.o samples/*/main.o
exit $fail
