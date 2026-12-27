# 3D 지형

시드로 섬을 만들고, 고치고, 길을 내고, 나무를 심는다. 보이는 땅과 부딪히는 땅이 같다. `graphics.useLayers3D`가 있는 Mika로 빌드한다.

블록은 `표시 > 지형 만들기`와 `지형에 심기`다. 코드에서는 다음처럼 쓴다.

```mika
import MikaTerrain

this.onStart(function() -> void {
    MikaTerrain.Terrain land = MikaTerrain.Terrain(7, 3600.0, 256)     // 시드, 한 변의 길이, 한 변의 칸 수
    land.height = 420.0
    list<int> areas = land.regions(38.0)
    MikaMath.Vec3 low = land.lowest(areas)
    MikaMath.Vec3 high = land.highest(areas)
    land.road(land.route(low.x, low.z, high.x, high.z, 38.0), 34.0)
    land.scatter(MikaTerrain.ready("pine", 60.0))
    this.setTerrain(land)
})
```

지형의 좌표는 가운데가 `(0, 0)`이고, 높이 `sea`(처음은 0)가 물의 높이다. 물은 그리지 않으므로 넓은 오브젝트를 따로 둔다. 오브젝트의 크기를 바꿔도 지형은 그대로다.

## 설정

만들기(`build`) 전에 고친다. 높이를 묻거나 `setTerrain`을 부르면 저절로 만들어진다.

| 이름 | 뜻 |
|---|---|
| `height` `sea` | 산의 대략의 높이, 물의 높이 |
| `wave` `layers` `warp` | 언덕의 너비, 잔 굴곡의 겹, 구불구불한 정도 |
| `ridge` `steps` | 산등성이의 세기, 층진 고원의 수(0이면 없음) |
| `island` | 1이면 가장자리가 바다에 잠기고 0이면 끝까지 땅이다 |
| `erosion` `talus` | 가파른 곳을 무너뜨리는 횟수와 각도 |
| `ground` | 모래, 풀, 바위, 눈의 `Ground(색, 소스 그림, 그림 한 장의 길이)` |
| `grain` `near` | 얼룩의 세기, 가장 촘촘하게 그리는 범위(조각 수) |

같은 시드와 설정이면 언제나 같은 땅이다. 저장할 때는 시드와 설정만 남기면 된다. 만드는 법이 바뀌면 `MikaTerrain.version()`이 오른다. 모양을 스스로 정하려면 `Terrain`을 상속해 `shape(x, z)`를 다시 쓴다.

## 묻기와 고치기

| 이름 | 하는 일 |
|---|---|
| `heightAt` `normalAt` `slopeAt` | 그 자리의 높이, 방향, 기운 각도 |
| `biomeAt` | 바다 해변 풀밭 숲 바위 눈 |
| `raise(x, z, 반지름, 양)` `flatten(x, z, 반지름, 높이)` | 돋우기(음수면 파기), 고르기. 바뀐 조각만 다시 만든다 |
| `road(점들, 너비)` | 길을 낸다. 심기 전에 부른다 |
| `regions(비탈)` | 걸어서 이어진 땅의 번호. 0이 가장 넓고 물은 -1 |
| `route(x0, z0, x1, z1, 비탈)` | 걸어갈 수 있는 길. 심은 나무와 바위를 피한다. 없으면 빈 목록 |

## 심기

`scatter(Plant)`는 서로 `gap`만큼 떨어뜨리고, 높이 `low`~`high`, 비탈 `steep`, `biomes`에 맞는 자리에만 심으며 길은 피한다. `ready("pine" "tree" "rock" "grass", 간격)`은 바로 쓸 수 있는 것이고, 직접 만든 메시는 `Plant("이름", [메시들], 간격)`으로 심는다. `thick`이 0보다 크면 그 굵기의 기둥으로 부딪힌다. `nearest(이름, x, z, 거리)`로 찾아 `remove(번호)`로 벤다.

## 한계

- 격자 하나에 높이 하나라서 동굴과 튀어나온 절벽은 없다. 그런 것은 메시(`setMesh`)를 따로 놓는다.
- 처음 만들 때 한꺼번에 만든다. 끝없이 이어지는 땅은 아직 없다.
- 심은 것은 조각마다 한 메시로 묶어 그린다. 먼 나무를 단순한 모양으로 바꾸지는 않고 `far`보다 멀면 그리지 않는다.
- 편집기에서 땅을 손으로 빚는 도구는 아직 없다. 코드와 블록으로 만들고 실행해서 본다.

예제: `samples/3D 시드 섬`. 시험: `src/terrain_test.mika`, `src/physics_test.mika`.
