# 3D 수학과 직접 만드는 메시

게임의 Mika 코드에서 `import MikaMath`로 씁니다. 블록만 쓰는 게임에는 필요 없습니다. Mika는 `graphics.createMesh`가 있는 판이어야 합니다.

## 약속

- x 오른쪽, y 위, z 뒤(보는 사람 쪽). 앞은 -z다. 엔진의 단위 그대로이며 사람 키가 60입니다.
- 각도는 모두 도입니다. 회전 (rx, ry, rz)은 오브젝트와 같이 z축, x축, y축 차례로 돕니다.
- 행렬은 열 우선이고 벡터는 오른쪽에 곱합니다. `a.times(b)`는 b를 먼저 합니다. 행렬과 회전 모두 같습니다.
- 벡터의 계산은 새 벡터를 돌려줍니다. 닿지 않은 광선은 `null`입니다.
- 삼각형은 앞에서 볼 때 시계 반대 방향으로 적습니다. 뒷면도 그려지지만 빛은 앞면을 기준으로 계산합니다.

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
| `MeshData()` | `positions` `normals` `uvs` `colors` `indices`. 자리와 번호 말고는 비워도 됩니다 |
| `vertex(p)` `triangle(a, b, c)` `quad(a, b, c, d)` `at(i)` `put(i, p)` | 꼭짓점과 삼각형 |
| `append(o)` `transform(m)` `smoothNormals()` `tangents()` `low()` `high()` | 붙이기, 옮기기, 법선, 크기 |
| `moved()` | 자리와 법선만 바꾼 것을 알립니다. 올려 둔 것을 고쳐 쓰므로 빠릅니다 |
| `changed()` | 삼각형, uv, 색까지 바꾼 것을 알립니다. 새로 올립니다 |
| `problem()` | 그릴 수 없는 까닭. 괜찮으면 빈 글 |
| `오브젝트.setMesh(m)` | 오브젝트를 메시로 보입니다. 크기는 메시에 맞춥니다 |
| `오브젝트.setMeshImage("소스")` | uvs에 맞춰 그림을 입힙니다 |

메시의 (0, 0, 0)이 오브젝트의 자리입니다. 여러 오브젝트가 메시 하나를 함께 써도 됩니다.
300번 그리는 동안 쓰지 않은 메시는 비디오 메모리에서 내리고, 다시 쓰면 다시 올립니다.

## 충돌

`setMesh`를 쓴 오브젝트의 `physics`가 `solid`나 `oneway`면 보이는 삼각형 그대로 부딪힙니다. `sheet()`로 만든 고른 격자는 땅으로, 나머지는 나무(BVH)로 찾으며 엔진이 알아서 고릅니다. `moved()`나 `changed()`를 부르면 충돌 모양도 다시 만들므로, 틱마다 움직이는 큰 메시에는 `solid`를 쓰지 않습니다. 자리와 회전만 바꾸는 것은 괜찮습니다.

- 메시는 앞면 쪽에서 오는 알약 몸만 막습니다. 닫힌 모양이나 땅이면 그대로 쓰면 됩니다. 상자 몸과 광선은 양면에 닿습니다.
- `body`, `mover`, `box`인 메시는 그 크기의 상자로 움직입니다. 불러온 3D 모델(`setModel`)도 아직 상자로 부딪힙니다.

알약 몸은 울퉁불퉁한 땅을 매끄럽게 걷습니다. 블록은 `물리 > 알약 몸으로 움직이기`다.

```mika
this.usePlatformer(5, 15)
this.useCapsule(50, 18)     // 50도까지 오르고, 높이 18까지의 턱은 그냥 오른다
```

| 이름 | 하는 일 |
|---|---|
| `useCapsule(비탈, 턱)` `useBox()` | 몸의 모양. 처음은 상자입니다 |
| `onGround` `ground` `groundNormal()` | 섰는가, 무엇 위인가, 바닥의 방향 |
| `castRay(at, way, far)` | 선이 벽에 처음 닿은 곳 |
| `castCapsule(low, top, radius, way, far)` | 굵은 선을 밀어 처음 닿는 곳. `low`와 `top`이 같으면 공입니다 |
| `findLedge(reach, high)` | 보는 쪽 벽의 윗면. 올라설 자리가 없으면 `null`. 기어오르기의 규칙은 게임이 정합니다 |

셋의 답은 `Hit`이고 `name`(닿은 오브젝트) `at` `normal` `distance` `triangle`(메시일 때)이 있습니다. 닿지 않으면 `null`입니다.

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
| `Noise(시드)` | `next` `range` `at`(Perlin) `layers`(fBm) `ridges`. 같은 시드는 늘 같은 값입니다 |

예제: `samples/3D 직접 만든 섬`. 시험: `src/math_test.mika`.
