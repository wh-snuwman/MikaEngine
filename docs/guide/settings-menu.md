# 설정 창

게임을 멈추고 화면 가운데에 띄우는 설정 창. 2D와 3D 게임 모두에서 씁니다. 코드로만 만듭니다(블록은 없습니다).

```
this.useSettings("설정", "escape")            // 이 키로 열고 닫는다
this.settingsPage("소리")                      // 왼쪽 갈피. 뒤에 넣는 설정이 여기에 들어간다
this.settingSlider("music", "배경음악", 0, 100, 45, "%")   // 이름, 글, 가장 작은 값, 가장 큰 값, 처음 값, 단위
this.settingSwitch("full", "전체 화면", false)
this.settingChoice("quality", "선명도", ["자동", "높음", "낮음"], 0)   // 값은 순서 (0부터)
this.settingButton("quit", "게임 끝내기")
this.onSetting(function(string name, float value) -> void {
    if (name == "music") { this.setMusicVolume(value) }
    if (name == "full") { this.setFullscreen(value > 0.5) }
    if (name == "quit") { this.quitGame() }
})
```

- `onSetting`은 설정을 모두 넣은 뒤에 부릅니다. 부르는 즉시 저장된 값(없으면 처음 값)마다 한 번씩 실행되므로, 값을 적용하는 코드를 따로 쓰지 않아도 됩니다. 안에서 `wait`는 쓸 수 없습니다.
- 값은 `save.txt`에 `설정.이름`으로 남습니다. 막대는 손을 뗄 때 저장합니다.
- `setting("music")`은 지금 값, `openSettings(true/false)`는 코드로 열고 닫기, `settingsOpen()`은 열려 있는지.
- 한 갈피에 여섯 개까지 보입니다.
- 열려 있는 동안 게임은 멈추고, `cameraMouseLock`으로 붙든 포인터를 놓아줍니다. 이어지는 소리와 음악은 계속 납니다.
- 키보드: 위아래로 고르고, 좌우로 바꾸고, Enter로 누르고, Tab으로 갈피를 넘깁니다.
- 편집기 안에서 돌릴 때 Esc를 쓰는 설정 창이 있으면 Esc가 게임을 끝내지 않습니다. F5로 끝냅니다. 전체 화면은 편집기 안에서는 동작하지 않습니다.

함께 쓰는 것: `setRenderScale(percent)` 3D 해상도 고정, `showFps(on)` 초당 장수, `setLookInverted(on)` 마우스 위아래 뒤집기, `cameraMouseLock(percent)` 마우스 감도, `setVolume`, `setMusicVolume`.
