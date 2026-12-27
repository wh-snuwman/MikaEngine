# 3D 모델의 동작, 뼈, 쓰러지기

뼈대와 애니메이션이 든 `glb`, `gltf` 모델에 씁니다. 블록은 `표시` 묶음에 있습니다. 예제: `samples/3D 절벽 오르기`(모델과 동작도 이 저장소에서 만든 것입니다).

```mika
this.loadAllSources()
this.usePlatformer(5, 15)
this.autoClips(5)                                          // 5는 뛰는 동작이 자연스러운 빠르기
this.autoLimbs("hand.L", "hand.R", "foot.L", "foot.R")     // 손은 벽을, 발은 바닥을 짚는다
this.onKey("e", function() -> void { this.playClipOnceOn("chest", "wave", 0.1) })
```

| 이름 | 하는 일 |
|---|---|
| `playClip(동작, 초)` `playClipOnce` | 되풀이 / 한 번. 초 동안 지금 자세에서 부드럽게 넘어갑니다. 한 번짜리가 끝나면 `onClipEnd` |
| `playClipOn(뼈, 동작, 초)` `playClipOnceOn` `stopClipOn(뼈, 초)` | 그 뼈와 거기 달린 것만 다른 동작을 합니다 |
| `setClipSpeed(%)` `clipName()` `clipTime()` | 빠르기, 지금 동작, 흐른 초 |
| `autoClips(뛰는 빠르기)` | `idle walk run jump fall climb hang`을 움직임에 맞춰 고릅니다. 없는 이름은 건너뜁니다. `playClip`을 부르면 풀립니다 |
| `setBoneTurn(뼈, 끄덕, 좌우, 갸웃)` | 동작 위에 더 돌립니다. 고개 돌리기 |
| `setBoneReach(뼈, x, y, z, 세기%)` | 손이나 발이 그 자리에 닿게 팔다리를 굽힙니다. 0이면 되돌립니다 |
| `autoLimbs(왼손, 오른손, 왼발, 오른발)` | 벽을 탈 때 손발이 벽을 짚고, 비탈에서 발이 바닥에 닿습니다. 안 쓰는 것은 `""` |
| `boneX(뼈)` `boneY` `boneZ` | 뼈가 있는 자리 |
| `attachToBone(이름, 뼈, x, y, z)` | 다른 모델의 뼈에 붙습니다. 손에 든 물건 |
| `goLimp()` `getUp()` `isLimp()` `isRising()` | 힘이 빠져 가던 쪽으로 쓰러지고, 손을 짚고 발을 디디며 1.6초에 걸쳐 일어납니다. 일어나는 동안(`isRising()`)은 걷지 못합니다. `autoLimbs`로 손발을 알려 주면 무릎과 팔꿈치가 제 방향으로만 굽습니다 |

- 동작이나 뼈를 쓰는 모델은 `h`(키)에 맞추어 고르게 커지고, 파일의 원점이 몸의 가운데, 가장 낮은 곳이 발밑이 됩니다. 쓰지 않는 모델은 예전처럼 `w h d`에 꼭 맞게 늘어납니다.
- 앞은 +z다. 이름은 대소문자를 가리지 않습니다. 없는 이름을 쓰면 있는 이름을 알려 줍니다.
- 뻗는 뼈는 위로 두 마디가 있어야 합니다(손 - 팔꿈치 - 어깨).
- 한계: 모프 타깃(표정)과 루트 모션은 없습니다. 쓰러진 몸은 다른 몸이나 밀리는 상자를 밀지 않고, 마디가 사람처럼 꺾이는 각도까지 지키지는 않습니다.
