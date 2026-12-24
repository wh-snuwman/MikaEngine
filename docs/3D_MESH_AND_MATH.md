# 3D 수학과 직접 만드는 메시

게임의 Mika 코드에서 `import MikaMath`로 쓴다. 블록만 쓰는 게임에는 필요 없다. Mika는 `graphics.createMesh`가 있는 판이어야 한다.

## 약속

- x 오른쪽, y 위, z 뒤(보는 사람 쪽). 앞은 -z다. 엔진의 단위 그대로이며 사람 키가 60이다.
- 각도는 모두 도다. 회전 (rx, ry, rz)은 오브젝트와 같이 z축, x축, y축 차례로 돈다.
- 행렬은 열 우선이고 벡터는 오른쪽에 곱한다. `a.times(b)`는 b를 먼저 한다. 행렬과 회전 모두 같다.
- 벡터의 계산은 새 벡터를 돌려준다. 닿지 않은 광선은 `null`이다.
- 삼각형은 앞에서 볼 때 시계 반대 방향으로 적는다. 뒷면도 그려지지만 빛은 앞면을 기준으로 계산한다.

## 메시

```mika
import MikaEngine
import MikaMath

this.onStart(function() -> void {
    MikaMath.Noise noise = MikaMath.Noise(2026)
    MikaMath.MeshData land = MikaMath.sheet(900.0, 900.0, 96, 96, function(float x, float z) -> float {
        return noise.layers(x * 0.004, 0.0, z * 0.004, 5) * 200.0
    })
    this.setMesh(land)
})
```

| 이름 | 하는 일 |
|---|---|
| `MeshData()` | `positions` `normals` `uvs` `colors` `indices`. 자리와 번호 말고는 비워도 된다 |
| `vertex(p)` `triangle(a, b, c)` `quad(a, b, c, d)` `at(i)` `put(i, p)` | 꼭짓점과 삼각형 |
| `append(o)` `transform(m)` `smoothNormals()` `tangents()` `low()` `high()` | 붙이기, 옮기기, 법선, 크기 |
| `moved()` | 자리와 법선만 바꾼 것을 알린다. 올려 둔 것을 고쳐 쓰므로 빠르다 |
| `changed()` | 삼각형, uv, 색까지 바꾼 것을 알린다. 새로 올린다 |
| `problem()` | 그릴 수 없는 까닭. 괜찮으면 빈 글 |
| `오브젝트.setMesh(m)` | 오브젝트를 메시로 보인다. 크기는 메시에 맞춘다 |
| `오브젝트.setMeshImage("소스")` | uvs에 맞춰 그림을 입힌다 |

메시의 (0, 0, 0)이 오브젝트의 자리다. 여러 오브젝트가 메시 하나를 함께 써도 된다.
300번 그리는 동안 쓰지 않은 메시는 비디오 메모리에서 내리고, 다시 쓰면 다시 올린다.

**충돌은 아직 상자다.** `physics`를 켜면 오브젝트의 자리를 가운데로 한, 메시 크기의 상자에 부딪힌다. 땅의 굴곡을 따라 걷는 것은 다음 단계(R2)에서 한다.

## 수학

| 갈래 | 이름 |
|---|---|
| 수 | `clamp` `mix` `unmix` `remap` `smooth` `sinDeg` `cosDeg` `atanDeg` `acosDeg` |
| `Vec3` | `vec(x, y, z)` `heading(dir, up)`, `add` `sub` `mul` `dot` `cross` `length` `unit` `along` `across` `reflect` `toward` `angleTo` |
| `Quat` | `turned(rx, ry, rz)` `around(축, 각도)` `between(a, b)` `facing(방향)`, `times` `turn` `slerp` `inverse` `angles` |
| `Mat4` | `placed(자리, 회전, 크기)` `lookAt` `perspective` `flat`, `times` `point` `way` `normal` `inverse` `transpose` |
| `Transform` | 부모를 둔 자리, 회전, 크기. `attach` `world` `worldTurn` |
| `Ray` | `plane` `sphere` `box` `triangle` `capsule`. 결과 `Hit`에 `distance` `at` `normal` |
| 그 밖의 기하 | `nearestOnSegment` `nearestOnBox` `nearestOnTriangle` `planeDistance` `Frustum` |
| 곡선 | `curve`(Catmull-Rom) `bezier` `Follow`(부드럽게 따라가기) |
| `Noise(시드)` | `next` `range` `at`(Perlin) `layers`(fBm) `ridges`. 같은 시드는 늘 같은 값이다 |

예제: `samples/3D 직접 만든 섬`. 시험: `src/math_test.mika`.
