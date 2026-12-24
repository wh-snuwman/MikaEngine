# 3D 빛, 그림자, 하늘, 안개

모두 처음에는 꺼져 있어서 예전 3D 게임의 모습은 그대로다. 블록은 `카메라`의 `햇빛 그림자`, `하늘`, `안개`, `시각`이다. `graphics.setShadows3D`가 있는 Mika로 빌드한다.

```mika
this.onStart(function() -> void {
    this.setFog("#c4e2f5", 7000, 0, 0)
    this.setTime(8)
    this.setSunShadows(1600, "medium")
})
```

| 이름 | 하는 일 |
|---|---|
| `setSunShadows(거리, 품질)` | 해가 만드는 그림자. 카메라에서 거리까지 보인다. 0이면 끈다. 품질은 `low` `medium` `high` |
| `setSky(위, 지평선)` | 배경색 대신 하늘과 해를 그린다. 둘 다 `""`이면 없앤다 |
| `setFog(색, 거리, 바닥, 두께)` | 거리만큼 멀면 거의 가려진다. 0이면 끈다. 두께가 0보다 크면 높이 `바닥`까지 깔리고 그 위로 옅어진다 |
| `setTime(시각)` | 0~24. 해와 달의 자리와 색, 하늘과 안개의 색, 그늘의 밝기를 함께 정한다 |

- `setTime`은 안개의 색도 하늘에 맞춘다. 다른 색을 쓰려면 `setFog`를 나중에 부른다. 조금씩 늘리면 하루가 흐른다.
- 거리가 짧을수록 그림자가 또렷하다. 카메라 가까이는 촘촘하게, 멀리는 성기게 세 판으로 나눠 그린다.
- `high`는 `medium`보다 훨씬 무겁다. 비디오 메모리도 판이 200MB쯤이다(`medium` 50MB, `low` 13MB). 사양이 낮은 컴퓨터에서는 `low`를 쓴다.
- 비치는 오브젝트는 그림자를 드리우지 않는다. 구멍이 있는 그림은 구멍 모양대로 드리운다.
- 햇빛 그림자를 켜면 발밑의 둥근 그림자는 옅어진다. `showShadows(false)`로 아예 끌 수 있다.

한계: `setGlow`의 불빛은 그림자를 만들지 않는다. 구름은 `setAir`로 넣고, 하늘 그림은 없다. 빛 번짐과 구석 그늘은 `3D_LOOK_AND_PARTICLES.md`.

예제: `samples/3D 시드 섬`. 시험: Mika의 `tests/light3d.mika`, `src/terrain_test.mika`.
