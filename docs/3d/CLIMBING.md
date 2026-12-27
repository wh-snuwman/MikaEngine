# 3D 벽 타기, 절벽 모델, 카메라

예제: `samples/3D 절벽 오르기`. 블록은 `물리`, `카메라`, `이벤트` 묶음에 있다. 모두 부르기 전에는 꺼져 있다.

```mika
// 절벽: 3D 모델을 보이는 모양 그대로 부딪힌다
this.loadAllSources()
this.physics = "solid"
this.collideAs("mesh")

// 등반가
this.usePlatformer(3, 10)
this.useCapsule(50, 12)
this.useClimbing(2.2, 9, "f")      // 속도, 쉬지 않고 오를 수 있는 초, 누르고 있을 키
this.cameraAvoidWalls(true)
this.onLand(function() -> void {
    if (this.fallHeight() > 300) { this.send("다침") }
})
```

| 이름 | 하는 일 |
|---|---|
| `collideAs("mesh")` | 벽인 3D 모델의 삼각형 그대로 부딪힌다. 동굴과 튀어나온 절벽이 된다. `"box"`가 처음 상태다 |
| `useClimbing(속도, 초, 키)` | 키를 누르고 있으면 보는 쪽의 벽을 잡고 방향키로 사방으로 움직인다. 속도 0이면 그만둔다 |
| `stopClimbing()` | 잡은 벽을 놓는다 |
| `climbing()` `climbStamina()` | 벽을 타거나 턱을 오르는 중인가, 남은 힘 0~100 |
| `setClimbStamina(n)` | 힘을 바꾼다. 음식, 쉼터 |
| `setGrip(%)` | 벽에 쓴다. 낮으면 미끄러지고 빨리 지친다. 0이면 못 잡는다 |
| `onLand` `fallHeight()` | 내려선 순간과 떨어진 높이. 가장 높던 곳에서 잰다 |
| `cameraAvoidWalls(true)` | 카메라와 보는 곳 사이에 벽이 있으면 앞으로 당긴다 |

- 위로 가다가 설 자리가 있으면 저절로 올라선다. 스페이스는 벽을 차고 뛴다. 모서리는 안쪽도 바깥쪽도 돌아간다.
- 설 수 있는 비탈(`useCapsule`의 첫 값)보다 가파른 면만 잡는다. 거의 천장인 면은 못 잡는다.
- 힘은 매달려만 있어도 천천히 줄고, 튀어나온 면에서는 더 빨리 준다. 땅에 서 있으면 2.5초에 다 돌아온다. 초를 0으로 하면 지치지 않는다.
- 움직이는 벽을 잡으면 함께 간다. 밀리는 상자(`box`)는 잡지 못한다.
- `collideAs`는 벽에만 쓰인다. 로드하기 전에는 상자로 부딪힌다. 삼각형이 많으면 처음 한 번 준비하는 시간이 든다.
