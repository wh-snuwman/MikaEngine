# 프로젝트
project.mika에 게임 이름, 화면 크기, 모든 오브젝트가 함께 쓰는 변수(Vars)가 있습니다. 변수는 float, string, bool, list<float>, list<string>, dict<string:float>, dict<string:string> 이고 이름은 영문입니다.
게임 변수는 this.vars.score = MikaEngine.declare(0) 으로 선언하고 this.vars.score, 오브젝트마다 따로 갖는 변수는 init에서 float this.hp = 3 처럼 만들어 this.hp로 씁니다.
좌표는 가운데가 (0, 0), 오른쪽이 +x, 위쪽이 +y. 960x540 화면은 x -480~480, y -270~270. 게임은 1초에 60틱입니다.

# 오브젝트 파일의 모양
import MikaEngine
from project import Vars

class Star : MikaEngine.GameObject {
    function init(Vars vars) {
        super.init("별", "star")
        Vars this.vars = vars
        this.place(100, -60, 40, 40)
        this.setColor("#ffd43b")
        this.tag = "item"
        float this.worth = 1
    }

    function label() -> string {
        return "${this.text(this.worth)}"
    }

    function scripts() -> void {
        this.onTouch("플레이어", function() -> void {
            this.collect(this.worth)
        })

        this.onStart(function() -> void {
            while (true) {
                this.angle += 2
                this.tick()
            }
        })
    }

    function collect(float amount) -> void {
        this.vars.score += amount
        this.playSound("coin")
        this.destroy()
    }
}
- super.init(이름, 모양). 이름은 장면 안에서 겹치지 않는 화면 이름(한글 가능)이고 파일 이름과 같게 합니다. 클래스 이름은 영문입니다.
- 모양: rect circle triangle star heart jelly(주인공) monster(적) coin cloud spike flag brick, text(글자. 높이가 글자 크기), image(this.image = "소스 이름". 그 소스를 this.loadSource("이름")이나 this.loadAllSources()로 먼저 로드해야 게임에 보입니다)
- init에서 더 쓸 수 있는 것: this.angle, this.setAlpha(0~100), this.physics = "none"|"body"(중력)|"mover"(벽에 막힘)|"solid"(벽)|"oneway"(아래에서 통과하는 발판)|"box"(밀 수 있고 쌓이는 상자), this.visible = false, this.fixed = true(카메라와 상관없이 화면에 고정. 점수판에 쓴다)
- label()은 보이는 글입니다. 값이 바뀌면 저절로 바뀝니다. 없으면 생략합니다. 숫자는 this.text(값)으로 글자로 바꿉니다.

# 이벤트 (scripts() 안에서 등록)
- this.onStart(function() -> void { ... }): 장면이 시작되면 한 번 실행
- this.onUpdate(function() -> void { ... }): 1/60초마다 실행
- this.onTimer(float, function() -> void { ... }): 정한 시간마다 되풀이해서 실행
- this.onKey(string, function() -> void { ... }): 키를 누르는 순간 실행
- this.onKeyUp(string, function() -> void { ... }): 키를 떼는 순간 실행
- this.onClick(function() -> void { ... }): 마우스로 이 오브젝트를 누르는 순간 실행
- this.onTouch(이름, function() -> void { ... }): 닿는 순간 한 번 실행. 떨어졌다 다시 닿으면 또 실행. #태그도 된다
- this.onMessage(string, function() -> void { ... }): send, sendTo로 보낸 신호를 받으면 실행
- this.onClone(function() -> void { ... }): 복제본이 생기면 그 복제본에서 한 번 실행. 인스턴스 생성하기, 생성, 발사 블록으로 생긴 오브젝트
- this.onRightClick(function() -> void { ... }): 마우스 오른쪽으로 이 오브젝트를 누르는 순간 실행
- this.onTouchEnd(이름, function() -> void { ... }): 닿아 있다가 떨어지는 순간 실행
- this.onWhen(function() -> bool { return 조건 }, function() -> void { ... }): 조건이 거짓에서 참이 되는 순간 실행
- this.onState(string, function() -> void { ... }): enterState로 그 상태가 되면 실행. 다른 상태로 바뀌면 도중에 멈춘다. 적 AI, 보스 패턴에 쓴다
- this.onAnimEnd(function() -> void { ... }): 한 번만 재생하는 애니메이션이 끝나면 실행
- this.onClipEnd(function() -> void { ... }): 3D. playClipOnce로 한 번 재생한 동작이 끝나면 실행
- this.onLand(function() -> void { ... }): 3D. 떠 있다가 바닥에 닿는 순간 실행. 떨어진 높이는 fallHeight. 낙하 피해에 쓴다
- this.onNetJoin(function() -> void { ... }): 서버: 손님이 들어오면. 손님: 서버에 이어지면
- this.onNetLeave(function() -> void { ... }): 서버: 손님이 나가면. 손님: 서버와 끊기거나 접속하지 못하면
- this.onNetMessage(string, function() -> void { ... }): 그 이름의 글을 받으면. 내용은 netData, 보낸 손님은 netWho
- this.onNetWeb(function() -> void { ... }): 내용은 netData, 상태 번호는 netStatus
- this.onNetRequest(function() -> void { ... }): 경로는 netPath, 보낸 글은 netData. 기다리지 말고 바로 답한다
- this.onWinClose(function() -> void { ... }): 바로 닫지 않고 이 블록을 돌린다. 끝내려면 '게임 프로그램 끝내기'. 2초 안에 한 번 더 누르면 닫힌다
- this.onWinFocus(function() -> void { ... }): 
- this.onWinBlur(function() -> void { ... }): 
- this.onWinResize(function() -> void { ... }): 크기는 winWidth, winHeight
- this.onTermInput(function() -> void { ... }): 터미널에 글을 치고 Enter. 친 글은 termInput

# 할 수 있는 일
- this.send(string): 모든 오브젝트에게 보낸다
- this.sendTo(이름, string): 그 이름 또는 #태그인 오브젝트에게만 보낸다
- this.sendValue(string, float): 받는 쪽은 received로 값을 읽는다
- this.sendValueTo(이름, string, float): 피해량, 점수처럼 값을 함께 보낸다
- this.enterState(string): 이전 상태의 코드를 멈추고 새 상태의 이벤트를 실행한다
- this.wait(float): 초 단위로 기다린다
- this.tick(): 다음 프레임까지 쉰다
- this.clone(이름): 지금 상태를 물려받은 복제본을 만든다. self는 자기 자신
- this.spawn(이름, float, float): 2D. 처음 상태의 오브젝트를 그 자리에 새로 만든다. 총알, 적에 쓴다
- this.launch(이름, float, float): 이 자리에서 만들어 그 방향으로 날린다. 총알, 화살
- this.placeMap(string, string, 이름, float): 글로 그린 지도에서 그 글자가 있는 칸마다 오브젝트를 만든다. 이 오브젝트가 왼쪽 위 칸이다
- this.expireAfter(float): 기다리지 않는다. 총알, 이펙트의 수명
- this.stopOthers(): 지금 이것만 남기고 멈춘다
- this.setTimeScale(float): 슬로 모션. 100이 보통
- this.hitStop(float): 화면 전체가 잠깐 멈춘다. 타격감
- this.destroy(): 게임에서 없앤다
- this.goToScene(string): 변수는 유지된다
- this.restartGame(): 변수까지 초기화하고 첫 장면부터 다시 시작한다
- this.endGame(string): 글을 보여 주고 멈춘다. 클릭이나 스페이스로 다시 시작된다
- this.setOther(이름, string, float): 가장 가까운 그 오브젝트의 속성을 바꾼다
- this.setGroup(이름, string, float): 이름이나 #태그가 같은 것 전부
- this.moveX(float): 오른쪽이 +. body와 mover는 벽에 막힌다
- this.moveY(float): 위쪽이 +. body와 mover는 벽에 막힌다
- this.move(float): dir 방향으로 움직인다. 0 오른쪽, 90 위
- this.goTo(float, float): 2D. 가운데가 (0, 0)
- this.goToObject(이름): 오브젝트나 마우스 위치로
- this.moveMouse(float, float): 진짜 마우스 포인터를 옮긴다. 게임 화면 밖으로는 나가지 않는다
- this.glide(float, float, float): 2D. 도착할 때까지 이 스크립트가 기다린다
- this.tween(string, float, float, string): 기다리지 않고 부드럽게 바꾼다. x y w h angle alpha scale / linear in out inout back
- this.lookAt(이름): 이동 방향 dir을 그쪽으로 돌린다
- this.follow(이름, float): 한 번에 그만큼 다가간다. 반복 안에서 쓴다
- this.turnToward(이름, float): 이동 방향을 조금씩 돌린다. 반복 안에서 쓴다. 유도탄
- this.chasePath(이름, float): solid 벽을 돌아가는 길을 찾는다. 반복 안에서 쓴다
- this.attachTo(이름, float, float): 2D. 계속 따라다닌다. 그쪽이 왼쪽을 보면 반대편으로 간다. 무기, 체력바
- this.detach(): 붙어 있던 것을 푼다
- this.bounceOff(이름): 이동 방향과 속도를 반사한다. 반복 안에서 쓴다
- this.useArrowKeys(float): 한 번 실행하면 계속 적용된다. 0이면 해제
- this.wrapScreen(): 2D. 한 번 실행하면 계속 적용된다
- this.keepInside(): 2D. 한 번 실행하면 계속 적용된다
- this.usePlatformer(float, float): 한 번 실행하면 계속 적용된다. physics가 body여야 한다. 점프 15는 약 140 높이
- this.tuneJump(float, float, float): 발판을 벗어난 뒤와 착지 전에 누른 점프를 받아 준다. 점프 키를 일찍 떼면 그만큼만 오른다
- this.setAirJumps(float): 1이면 이단 점프
- this.setWallJump(float, float): 벽에 붙어 천천히 미끄러지고 점프하면 반대로 튄다
- this.passThrough(이름): 그 이름이나 #태그의 벽에는 막히지 않는다
- this.setVelocity(float, float): 2D. 프레임마다 움직이는 양
- this.addVelocity(float, float): 2D. 밀기, 넉백
- this.setPhysics(string): none, body(중력), mover(벽에 막힘), solid(벽), oneway(아래에서 통과하는 발판), box(밀 수 있고 쌓이는 상자)
- this.setGravity(float): 1이 보통, 0이면 뜬다
- this.setBounciness(float): 0 안 튀김, 1 그대로 튀김
- this.setFriction(float): 0~1. 땅에서 가로 속도가 줄어드는 비율
- this.show(): 보이게 한다
- this.hide(): 숨은 오브젝트는 닿지 않는다
- this.setText(string): 보이는 글을 바꾼다
- this.say(string, float): 기다리지 않는다
- this.setColor(string): #rrggbb
- this.setShape(string): 도형 이름
- this.setImage(string): 소스의 이름이나 번호. 먼저 로드해야 보인다. 걷기 같은 애니메이션에 쓴다
- this.setSheet(float, float): 스프라이트 시트. 칸 번호는 왼쪽 위부터 0
- this.playFrames(float, float, float, bool): 같은 것을 다시 실행해도 처음으로 돌아가지 않는다
- this.setFrame(float): 애니메이션을 멈추고 그 칸을 보인다
- this.setLayer(float): 클수록 앞에 보인다. 보통 0
- this.setSize(float, float): 2D. 기준 크기를 바꾼다
- this.setScale(float): 기준 크기가 100
- this.addScale(float): 더하거나 뺀다
- this.setAlpha(float): 0 투명, 100 불투명
- this.setFlip(string): left 또는 right
- this.particles(string, float): 조각이 터진다
- this.emitParticles(string, float, float, float, float, float, float, float): 방향과 수명을 정한다. 불꽃, 연기, 먼지
- this.startParticles(string): 불, 연기, 먼지, 비, 눈, 불똥, 물보라, 나뭇잎. 오브젝트를 따라다닌다. 비와 눈은 플레이어에 붙인다
- this.setParticles(string, float): 초당 개수, 수명, 크기, 빠르기, 퍼짐, 중력, 바람. 입자 내기 다음에 쓴다
- this.setParticleColors(string, string): 나올 때의 색과 사라질 때의 색
- this.stopParticles(): 이미 나온 것은 제 수명대로 사라진다
- this.playSound(string): jump coin hit win lose click laser powerup 또는 로드한 소리 소스(wav, mp3). 여러 번 부르면 겹쳐 난다
- this.playSoundAt(string, float): 로드한 소리 소스를 이 크기로 튼다. 0~100
- this.loopSound(string, float): 바람이나 파도처럼 끊김 없이 이어진다. 여러 개를 함께 낼 수 있고 다시 부르면 크기가 서서히 바뀐다. 0이면 끝난다
- this.playMusic(string): 로드한 소리 소스를 끝없이 되풀이한다. 한 번에 하나, 장면이 바뀌거나 같은 곡을 다시 틀어도 이어진다
- this.stopMusic(): 배경음악만 끈다
- this.stopSounds(): 소리 파일의 효과음과 배경음악을 끄고 크기를 100%로 되돌린다
- this.setVolume(float): 소리 파일의 효과음 크기. 0~100
- this.setMusicVolume(float): 0~100
- this.playNote(float, float): 60은 가운데 도, 1마다 반음
- this.cameraFollow(이름): self는 자기 자신
- this.cameraGoTo(float, float): 2D. 따라가기를 끄고 옮긴다
- this.cameraZoom(float): 100이 보통
- this.cameraShake(float): 맞았을 때 4~12
- this.cameraSmooth(float): 100이면 바로 붙는다. 보통 12
- this.cameraBounds(float, float, float, float): 2D. 이 밖은 보이지 않는다
- this.cameraOffset(float, float): 따라가는 대상에서 이만큼 옮긴 곳을 본다
- this.screenFade(string, float, float): 0이면 걷힌다. 장면이 바뀌어도 이어진다
- this.screenFlash(string, float): 맞았을 때, 폭발
- this.showHitboxes(bool): 모든 오브젝트의 테두리와 이름을 겹쳐 그린다. 확인용
- this.setBackground(string): #rrggbb
- this.loadAllSources(): 소스 저장소의 것을 모두 쓸 수 있게 한다
- this.loadSource(string): 그 소스를 쓸 수 있게 한다. 이름이나 번호
- this.saveText(string, string): 식에서 loadText(이름, 기본값)으로 읽는다
- this.saveData(string, float): 게임을 꺼도 남는다. 식에서 loadData(이름, 기본값)으로 읽는다
- this.goToXYZ(float, float, float): 3D. y가 높이이고 z는 보는 사람 쪽이 +
- this.glideXYZ(float, float, float, float): 3D. 도착할 때까지 이 스크립트가 기다린다
- this.moveZ(float): 3D. 보는 사람 쪽(뒤)이 +, 앞은 -
- this.attachXYZ(이름, float, float, float): 3D. 그 오브젝트가 도는 대로 함께 돈다. 무기, 모자
- this.attachToBone(이름, string, float, float, float): 3D. 뼈대가 있는 모델의 손에 물건을 들린다. 뼈가 움직이고 도는 대로 따라간다
- this.hangRope(float, float, string): 3D. 이 오브젝트의 발밑에서 늘어진다. 벽에 걸리고 출렁인다. 길이 0이면 없앤다
- this.tieRope(이름): 3D. 묶인 몸은 밧줄 길이보다 멀리 가지 못한다. 두 기둥 사이에 걸거나 사람을 묶는다
- this.cutRope(): 3D.
- this.throwItem(float, float, float, float): 3D. 손에서 떨어져 날아가고, 튀고 구르다 눕는다. 다시 붙이면 손에 들린다
- this.spawnXYZ(이름, float, float, float): 3D. 처음 상태의 오브젝트를 그 자리에 새로 만든다
- this.launchUp(이름, float, float, float): 3D. 각도는 바닥에서 본 방향(dir), 위아래는 +면 위쪽
- this.useCapsule(float, float): 3D. 상자 대신 둥근 몸으로 부딪혀 울퉁불퉁한 땅을 매끄럽게 걷는다. 비탈보다 가파르면 미끄러지고, 턱보다 낮은 것은 그냥 오른다
- this.collideAs(string): 3D. mesh는 벽인 3D 모델의 보이는 모양 그대로(튀어나온 절벽, 동굴), box는 상자로 부딪힌다. 움직이는 몸에는 box만 쓰인다
- this.useClimbing(float, float, string): 3D. 플랫포머 조작과 함께 쓴다. 키를 누르고 있으면 앞의 벽을 잡고 방향키로 움직이며, 위에 설 자리가 있으면 올라선다. 스페이스는 벽을 차고 뛴다. 힘은 땅에서 돌아오고 0초면 지치지 않는다
- this.useRopes(float, string): 3D. 가까운 밧줄을 잡는다. 위아래로 오르내리고, 옆으로 흔들고, 스페이스로 뛴다. 속도 0이면 그만둔다
- this.useSprint(float, float, string): 3D. 벽 타기와 같은 힘을 쓴다. 벽에서 누르면 누르는 쪽으로 훌쩍 도약한다
- this.setGrip(float): 3D. 벽에 쓴다. 100 보통, 낮으면 미끄러지고 빨리 지친다(얼음). 0이면 잡을 수 없다
- this.setClimbStamina(float): 3D. 음식, 쉼터. 지금 값은 climbStamina
- this.setAilment(string, float): 3D. 부상이나 배고픔만큼 힘의 한계가 준다. 0이면 낫는다. 지금 값은 ailment
- this.addAilment(string, float): 3D. 음수면 낫는다
- this.setExtraStamina(float): 3D. 힘이 바닥나면 쓴다. 저절로 차지 않는다. 지금 값은 extraStamina
- this.setVelocityXYZ(float, float, float): 3D. 프레임마다 움직이는 양
- this.addVelocityXYZ(float, float, float): 3D. 밀기, 넉백
- this.setSizeXYZ(float, float, float): 3D. 너비, 높이, 깊이
- this.showStaminaBar(string): 3D. 화면 왼쪽 아래에 이 오브젝트의 힘, 상태, 여분의 힘을 보인다. 그림은 무늬와 아이콘을 모은 소스(docs/3D_FIRST_PERSON.md), 비면 단색
- this.setModel(string): 3D. 소스에 넣은 glb, gltf, obj 파일로 보인다. 먼저 로드해야 보인다
- this.playClip(string, float): 3D. 뼈대가 있는 glb, gltf 모델의 동작. 이미 하고 있으면 그대로 둔다
- this.playClipOnce(string, float): 3D. 끝나면 마지막 자세로 멈추고 onClipEnd를 부른다
- this.playClipOn(string, string, float): 3D. 그 뼈와 거기 달린 것만 다른 동작을 되풀이한다. 달리면서 조준하기
- this.playClipOnceOn(string, string, float): 3D. 끝나면 저절로 풀린다. 걸으면서 손 흔들기, 때리기
- this.stopClipOn(string, float): 3D.
- this.setClipSpeed(float): 3D. 모델의 동작이 흐르는 빠르기
- this.autoClips(float): 3D. 서고 걷고 뛰고 뛰어오르고 떨어지고 벽을 탈 때 idle walk run jump fall climb hang 동작을 저절로 고른다. 없는 것은 건너뛴다. 0이면 그만둔다
- this.setBoneTurn(string, float, float, float): 3D. 동작 위에 더해진다. 모두 0이면 되돌린다
- this.setBoneReach(string, float, float, float, float): 3D. 손이나 발이 그 자리에 닿게 팔다리를 굽힌다. 세기 0이면 되돌린다
- this.autoLimbs(string, string, string, string): 3D. 벽을 탈 때 손과 발이 벽을 짚고, 비탈과 계단에서 발이 바닥에 닿는다
- this.goLimp(): 3D. 뼈대가 있는 모델이 뼈마디마다 떨어지고 벽과 바닥에 부딪힌다
- this.getUp(): 3D. 쓰러진 자리에서 다시 일어선다
- this.makeTerrain(float, float, float): 3D. 시드가 같으면 같은 섬이 나온다. 보이는 땅 그대로 부딪힌다. 물의 높이는 이 오브젝트의 y다
- this.plantTerrain(string, float): 3D. pine 바늘잎나무, tree 넓은잎나무, rock 바위, grass 풀. 알맞은 자리에만 심는다. 지형을 만든 다음에 쓴다
- this.setGlow(string, float): 3D. 이 오브젝트가 둘레를 비춘다. 범위 0이면 끈다. 한 화면에 8개까지
- this.setGloss(float): 3D. 0 무광, 100 매끈한 표면
- this.setSurface(float, float): 3D. 금속 0은 돌이나 나무, 100은 쇠. 거칠기 0은 거울, 100은 분필. 둘레의 하늘이 비친다. 금속이 0보다 작으면 되돌린다
- this.setShine(string, float): 3D. 100을 넘으면 빛 번짐과 함께 둘레가 빛난다. 다른 오브젝트를 비추지는 않는다. 0이면 끈다
- this.setSway(float, float): 3D. 밑동은 그대로 있고 위로 갈수록 휜다. 풀과 나무. 폭 0이면 멈춘다
- this.scatterCopies(float, float): 3D. 바닥에 맞추어 크기와 방향을 조금씩 다르게 그린다. 수천 개도 가볍다. 부딪히지 않는다. 0이면 지운다
- this.cameraGoToXYZ(float, float, float): 3D. 따라가기를 끄고 그곳을 가운데에 둔다
- this.cameraAngle(float, float): 3D. 좌우 0은 앞(-z)을 보고 +면 왼쪽으로 돈다. 위아래는 90이면 바로 위에서 내려다본다. 처음은 0, 20
- this.cameraTurn(float, float): 3D. 지금 각도에 더한다. 반복 안에서 쓴다
- this.cameraDistance(float): 3D. 보는 곳에서 물러난 거리
- this.cameraFirstPerson(이름, float): 3D. 1인칭. 카메라가 보는 쪽으로 그 오브젝트가 돈다
- this.cameraMouse(float): 3D. 한 번 실행하면 계속 적용된다. 0이면 해제
- this.cameraMouseLock(float): 3D. 포인터를 숨기고 마우스만 움직여 카메라를 돌린다. Esc로 풀고 화면을 클릭하면 다시 잡는다. 0이면 해제
- this.cameraBody(string): 3D. 1인칭에서 뼈대가 있는 자기 모델의 머리만 숨기고 팔다리를 보여 준다. 손은 앞에 조금 들고 있다
- this.cameraAvoidWalls(bool): 3D. 카메라와 보는 곳 사이에 벽이나 언덕이 있으면 앞으로 당기고, 트이면 천천히 물러난다
- this.cameraLens(float): 3D. 클수록 넓게 보인다. 보통 50
- this.setSun(float, float, float): 3D. 방향은 해가 있는 쪽. 높이 90이면 바로 위
- this.setAmbient(float): 3D. 햇빛이 닿지 않는 곳의 밝기. 밤은 10쯤
- this.setSunShadows(float, string): 3D. 물체와 땅에 지는 진짜 그림자. 거리는 카메라에서 그림자가 보이는 곳까지이고 0이면 끈다. 짧을수록 또렷하다. 품질은 low medium high
- this.setSky(string, string): 3D. 배경색 대신 위에서 지평선으로 이어지는 하늘과 해를 그린다
- this.setFog(string, float, float, float): 3D. 거리만큼 떨어지면 거의 보이지 않는다. 0이면 끈다. 두께가 0보다 크면 바닥 높이까지 깔리고 그 위로 옅어진다
- this.setTone(float, float): 3D. 밝은 빛이 하얗게 뭉개지지 않고, 빛나는 것 둘레가 번진다. 밝기 0이면 끈다
- this.setCornerShade(float, float): 3D. 벽과 바닥이 만나는 구석, 물건 사이의 틈을 어둡게 한다. 폭 0이면 끈다
- this.setGraphicsQuality(string): 3D. 게임이 정한 그림자, 번짐, 구석 그늘을 사양에 맞게 줄인다. 높음은 모두 그대로
- this.setTime(float): 3D. 0~24. 해와 달의 자리, 하늘과 안개의 색, 그늘의 밝기를 함께 바꾼다. 조금씩 늘리면 하루가 흐른다
- this.showShadows(bool): 3D. 움직이는 오브젝트 아래의 둥근 그림자
- this.netHost(float): 이 컴퓨터에서만 접속할 수 있는 서버를 연다
- this.netHostPublic(float): 다른 컴퓨터도 접속할 수 있는 서버. 암호화와 로그인이 없다. 믿는 내부망에서만
- this.netJoin(string, float): 열어 둔 서버에 접속한다. 암호화 없음. 'wss://도메인'이면 암호화
- this.netHostSecure(float): 다른 컴퓨터도 접속. 통신이 암호화된다. 손님에게 '접속 코드' 값을 알려 준다
- this.netJoinSecure(string, float, string): 서버가 알려 준 접속 코드가 있어야 한다
- this.netHostDomain(float, string): Windows에 설치된 공인 인증서를 쓴다. 손님은 '서버 연결'에 wss://도메인
- this.netSend(string, string): 손님은 서버에게, 서버는 모든 손님에게
- this.netReply(string, string): 서버에서, 방금 보낸 손님에게만
- this.netOthers(string, string): 서버에서, 받은 것을 다른 손님에게 전한다
- this.netClose(): 서버를 닫거나 접속을 끊는다
- this.netGet(string): 답은 나중에 '웹 답이 오면'으로 온다
- this.netPost(string, string): POST 요청
- this.netShare(): '매 프레임'에 넣는다. 다른 손님 화면의 내 모습이 따라 움직인다
- this.netGhost(이름): 위치를 나누는 손님마다 그 오브젝트를 하나씩 만들어 움직인다. 조작 코드가 없는 오브젝트를 쓴다
- this.netRoomJoin(string): 서버에서. 위치는 같은 방끼리만 보인다
- this.netRoomSend(string, string, string): 서버에서, 그 방의 모두에게
- this.netSendTo(float, string, string): 서버에서
- this.netKick(float): 서버에서
- this.netBan(float): 서버에서. 연결을 끊고, 서버를 닫을 때까지 같은 주소의 접속을 받지 않는다
- this.netLimit(float): 서버에서. 정하지 않거나 0이면 제한이 없다
- this.netAddressLimit(float): 서버에서. 한 사람이 자리를 다 차지하지 못하게 한다. 정하지 않으면 100, 0이면 제한이 없다. 같은 집이나 학교는 주소가 같다
- this.netRate(float): 서버에서. 넘친 것은 버리지 않고 천천히 받는다. 정하지 않으면 500, 0이면 제한이 없다
- this.netSpeed(float): 서버에서. 1초에 이 거리보다 멀리 움직인 위치는 믿지 않고 버린다. 순간 이동과 속도 핵을 막는다. 0이면 보지 않는다
- this.netPut(string, string): 여러 값을 한 번에 보낼 때. 받는 쪽은 netField(이름)으로 읽는다
- this.netSendBag(string): 손님은 서버에게, 서버는 모든 손님에게. 보내면 묶음은 빈다
- this.netReplyBag(string): 서버에서
- this.netWebOpen(float): 이 컴퓨터에서만. 브라우저로 http://127.0.0.1:포트/ 를 연다
- this.netAnswer(float, string): '웹 요청이 오면' 안에서
- this.netHostTcp(float): 줄 단위 글. 다른 프로그램과 이야기할 때. 이 컴퓨터에서만
- this.netJoinTcp(string, float): 접속한 뒤에는 통신 탭의 보내기와 받기를 쓴다
- this.netUdp(float): 빠르지만 빠질 수 있다. 이 컴퓨터에서만. 0은 빈 포트
- this.netUdpPublic(float): 다른 컴퓨터의 것도 받는다. 암호화와 확인은 없다
- this.netUdpSend(string, float, string, string): 받는 쪽은 '통신 이름을 받으면'. 보낸 곳은 netAddress, netPort
- this.winQuit(): 창을 닫고 프로그램을 끝낸다. 편집기에서는 실행이 멈춘다
- this.winTitle(string): 창 블록은 '끝내기' 말고는 exe로 만든 게임에서만
- this.winIcon(string): 소스의 그림을 창 아이콘으로
- this.winSize(float, float): 
- this.winMove(float, float): 화면 왼쪽 위에서부터
- this.winCenter(): 
- this.winMinimize(): 
- this.winMaximize(): 
- this.winRestore(): 
- this.winFullscreen(): 
- this.winWindowed(): 
- this.winHideBar(): 제목 줄과 테두리를 없앤다. 닫기 단추도 없어지므로 끝낼 방법을 만든다
- this.winShowBar(): 
- this.winResizeOn(): 
- this.winResizeOff(): 
- this.winTop(): 
- this.winNotTop(): 
- this.winOpacity(float): 창 전체가 비친다. 100이면 다 보이고 0이면 보이지 않는다
- this.winClear(): 장면의 배경색을 그리지 않아 뒤의 바탕 화면이 비친다. 오브젝트는 그대로 보인다. 2D 게임에서만. 상단바 숨기기, 항상 위와 함께 쓰면 좋다. 창 밖은 그릴 수 없으니 바탕 화면 어디에나 놓으려면 전체 화면도 켠다
- this.winSolid(): 
- this.winThrough(): 배경 투명으로 비치는 자리를 누르면 뒤에 있는 프로그램이 눌린다. 오브젝트가 있는 자리는 게임이 받는다. 배경 투명 켜기, 항상 위와 함께 쓴다
- this.winThroughAll(): 창 어디를 눌러도 뒤에 있는 프로그램이 눌린다. 게임은 클릭을 받지 못하니, 끝내거나 다시 끌 방법을 만들어 둔다
- this.winThroughOff(): 창이 다시 클릭을 모두 받는다
- this.winCursorHide(): 창 위에서만
- this.winCursorShow(): 
- this.openGameOnly(): exe로 만든 게임에서. 블록이 없을 때와 같다
- this.openTerminalOnly(): exe로 만든 게임에서. 게임 창을 숨기고 터미널만 보인다. 서버에 쓴다. 터미널을 닫으면 끝난다
- this.openBoth(): exe로 만든 게임에서. 둘 다 보인다
- this.termTitle(string): 
- this.termPrint(string): 한 줄. 터미널을 열지 않았으면 콘솔에 남는다
- this.termColor(string, string): 
- this.termWrite(string): 줄을 바꾸지 않는다
- this.termClear(): 
- this.log(string): 편집기 콘솔에 남긴다
- this.dbTable(string): 이미 있으면 그대로 둔다. '시작 시'에 넣는다
- this.dbColumn(string, string, string): 이미 있으면 그대로 둔다. 행 번호 id는 만들지 않아도 있다
- this.dbPut(string, string): 열마다 하나씩 담고 '행 추가'를 하면 들어간다
- this.dbInsert(string): 담은 값으로 새 행을 만든다. 담지 않은 열은 빈 글이나 0. 번호는 dbLast
- this.dbFind(string, string, string, string): 맞는 행을 모두 찾는다. 수는 dbFound, 값은 dbGet으로 읽는다
- this.dbAll(string): 순위표처럼 전부 볼 때. 이어서 정렬하고 앞에서 몇 개만 남긴다
- this.dbAnd(string, string, string): 찾은 행 가운데 이것도 맞는 것만 남긴다
- this.dbOr(string, string, string): 찾은 행에 이것이 맞는 행도 더한다
- this.dbSort(string, string): 숫자 열은 크기로, 글자 열은 글자 차례로
- this.dbLimit(float): 나머지는 찾은 행에서 뺀다. 표에서 지우지는 않는다
- this.dbSet(string, string): 찾은 행을 모두 고친다
- this.dbAdd(string, float): 숫자 열에 더한다. 빼려면 음수
- this.dbDelete(): 표에서 지운다. 되돌릴 수 없다
- this.dbDropColumn(string, string): 그 열의 값도 모두 지워진다
- this.dbDropTable(string): 행도 모두 지워진다. 되돌릴 수 없다
- this.dbOpen(string): DB를 여러 개 쓸 때만. 열지 않고 쓰면 main이 열린다
- this.dbClose(): 저장하고 닫는다. 게임이 끝날 때는 저절로 닫힌다

속성(읽고 쓰기): this.x y w h angle dir vx vy. 읽기만: this.onGround, this.visible, this.scale(), this.mouseX(), this.mouseY(), this.mouseDown(), this.time(), this.stateName(), this.stateTime(), this.animFrame(), this.received()(sendValue로 받은 값), this.rightDown(), this.onScreen(), this.onWall()
값을 주는 함수(모두 앞에 this.를 붙입니다. this.max(a, b)처럼): touching(이름) key("left") pressed("space") distance(이름) angleTo(이름) count(이름) ray(각도, 길이) other(이름).x random(a, b) loadData("best", 0) abs round floor ceil sqrt pow sign min max clamp(v, a, b) lerp(a, b, t) sin(도) cos(도) text(숫자) number(글자) pad(숫자, 자릿수) sees(이름) rayHit(각도, 길이) cooldown("이름", 초) chance(퍼센트) approach(값, 목표, 양) angleDiff(a, b) loadText("이름", "기본")
이름 자리에는 "오브젝트 이름", "#태그", "edge"(화면 끝), "mouse", "self"를 씁니다.
키: left right up down space enter a~z 0~9. 기본 소리: jump coin hit win lose click laser powerup. 소스로 넣은 소리(wav, mp3)는 this.loadSource("이름")으로 로드한 뒤 this.playSound("이름")이나 this.playMusic("이름")으로 틉니다.

# 규칙
- 계속 도는 반복은 while (true) { ...; this.tick() } 처럼 한 바퀴마다 this.tick()을 부릅니다. this.tick(), this.wait(), this.glide()는 이벤트 코드와 거기서 부른 함수 안에서만 씁니다.
- 숫자 변수는 float로 만듭니다. 위의 기능으로 되는 일은 위의 기능으로 씁니다. 그래야 사용자가 블록으로도 고칠 수 있습니다. 그 밖의 Mika 코드(클래스, 리스트, 사전, 도우미 함수)도 필요하면 자유롭게 씁니다.
- 변수(필드, Vars, 지역 변수)와 함수 이름으로 쓸 수 없는 것: 위에 나온 속성과 함수 이름 전부(count, text, time, scale, move, turn ...)와 id name tag image shape world alpha layer wall air. foeCount, moveSpeed처럼 뜻을 붙여 짓습니다.
- Mika에는 기본 인자, 함수 오버로딩, 한글 변수 이름이 없습니다. 글과 숫자는 바로 더할 수 없으니 this.text()로 바꿉니다. return; 뒤에 코드가 이어지면 세미콜론을 붙입니다.
- 주인공 조작은 onStart에서 this.usePlatformer(속도, 점프) (physics "body")나 this.useArrowKeys(속도)를 한 번 부르는 것이 좋습니다. 점프 15는 약 140 높이라서 발판 사이는 110 이하로 합니다.
- 계속 나오는 것(총알, 적)은 원본을 this.visible = false로 두고 this.spawn("총알", x, y)로 만듭니다. 만들어진 것의 행동은 onClone에 쓰고, 화면을 벗어나면 this.destroy()를 부릅니다.
- 벽과 발판은 this.angle로 기울이면 비탈이 되고, 약 50도까지 걸어 올라갑니다. 움직이는 발판은 glide나 vx, vy로 움직이면 위에 있는 것을 태우고 갑니다.
- 이기는 조건과 지는 조건을 두고 this.endGame("글")로 끝냅니다. 화면 위 글자는 y 230 근처, 바닥은 y -240 근처가 좋습니다.

# 3D 프로젝트
창(exe에서만): this.winTitle(글), winHideBar(), winShowBar(), winIcon(소스), winFullscreen(), winWindowed(), winSize(w, h), winMove(x, y), winQuit(), winCenter(), winTop()/winNotTop(), winOpacity(0~100), winClear()/winSolid()(2D에서 배경만 투명), winThrough()/winThroughAll()/winThroughOff()(비치는 자리만/전부/끄기: 누르면 창 뒤의 프로그램이 눌림), winResizeOff(), winCursorHide(). 사건: onWinClose, onWinFocus, onWinBlur, onWinResize(함수). 값: winWidth(), winHeight(), screenWidth(), screenHeight(), winFocused(). 터미널: this.openBoth()/openTerminalOnly() 뒤에 termPrint(글), termColor("#rrggbb", 글), termClear(), this.onTermInput(함수), this.termInput().
온라인 기능(통신 블록): this.netHost(포트), this.netJoin(주소, 포트), 암호화: this.netHostSecure(포트), this.netCode(), this.netJoinSecure(주소, 포트, 코드), this.netHostDomain(포트, 도메인), this.onNetJoin, this.onNetLeave, this.onNetMessage(이름, 함수), this.netSend/netReply/netOthers(이름, 글), this.netData(), this.netWho(), this.netCount(), this.netGet(url), this.onNetWeb. 고급: this.netShare(), this.netGhost(이름), netRoomJoin/netRoomSend/netSendTo/netKick/netBan, 서버 보호 netLimit(명)/netAddressLimit(명)/netRate(초당 메시지)/netSpeed(위치 동기화 최대 속도), netPut/netSendBag/netField, netWebOpen/onNetRequest/netAnswer, netHostTcp/netJoinTcp, netUdp/netUdpSend. 자세한 것은 docs/ONLINE.md.
DB(서버 게임의 저장소): this.dbTable("표"), this.dbColumn("표", "열", "text"나 "num")을 onStart에서 만들고, 넣기는 this.dbPut("열", "글") 여러 번 뒤에 this.dbInsert("표"). 찾기는 this.dbFind("표", "열", "=" "!=" ">" "<" ">=" "<=" "contains" "starts", "글")이나 this.dbAll("표") 다음에 dbAnd, dbOr("열", 비교, "글"), dbSort("열", "desc"나 "asc"), dbLimit(수). 찾은 행은 this.dbFound()개이고 this.dbGet(1부터, "열")은 글, this.dbNumber(1부터, "열")은 수, this.dbRow(번호)는 netField로 읽는 묶음. 찾은 행 모두 고치기는 dbSet("열", "글")와 dbAdd("열", 수), 지우기는 dbDelete(). 열 "id"는 행 번호. dbSum, dbAverage, dbMin, dbMax("열"), dbRows("표"), dbLast(), dbError(). 값은 모두 글로 넘깁니다. 자세한 것은 docs/DATABASE.md.
project.mika의 settings()가 MikaEngine.Settings3D("이름", 너비, 높이)를 주면 3D 프로젝트입니다. 만들 때 정해지므로 바꾸지 않습니다. MikaEngine.Settings면 2D이고 아래는 쓰지 않습니다.
- 좌표: x 오른쪽, y 위, z 보는 사람 쪽(뒤). 앞은 -z입니다. 크기와 빠르기의 단위는 2D와 같습니다(사람 40x60x40, 걷기 5, 점프 15는 약 140 높이).
- 모양: box, sphere, cylinder(서 있는 원기둥), text(공간에 떠서 카메라를 보는 글), image(세워 둔 그림 판), model(this.image = "소스 이름". glb gltf obj. 먼저 loadSource로 로드합니다). 모델은 w h d에 꼭 맞게 늘어나고 앞면이 +z입니다.
- init에서: this.place(x, y, 너비, 높이) 다음에 this.z, this.d(깊이, 처음 60), this.rx, this.ry(몸의 방향), this.angle(z축 회전)을 씁니다. 바닥은 d도 크게 합니다. 예) this.place(0, -20, 800, 40)과 this.d = 800이면 윗면이 y 0입니다.
- this.fixed = true인 오브젝트는 2D처럼 화면에 그립니다. 점수판과 안내 글은 모두 이렇게 만들고, 이때만 rect나 star 같은 2D 모양을 씁니다.
- 속성(읽고 쓰기): 2D의 것과 this.z d rx ry vz. 읽기만: this.mouseZ(), this.cameraYaw(), this.cameraPitch(), this.climbing(), this.climbStamina(), this.fallHeight(), this.clipName(), this.isLimp(), this.isOnRope(), this.isThrown(), this.boneX("뼈"), this.boneY("뼈"), this.boneZ("뼈"). mouseX와 mouseZ는 마우스가 가리키는, 이 오브젝트 높이의 바닥 자리입니다.
- dir은 바닥에서 본 방향입니다. 0은 +x, 90은 앞(-z)이고 언제나 ry = dir + 90입니다. move, launchUp, follow, turnToward가 이 방향을 씁니다.
- 조작: usePlatformer(속도, 점프)와 useArrowKeys(속도)는 카메라가 보는 쪽을 앞으로 삼아 바닥을 걷고 몸도 그쪽으로 돕니다. 점프는 스페이스입니다.
- 카메라: 처음에는 (0, 0, 0)을 앞쪽 위 20도에서 봅니다. 주인공의 onStart에서 this.cameraFollow("self"), this.cameraAngle(0, 25), this.cameraMouse(100)을 부르는 것이 보통입니다. 1인칭은 this.cameraFirstPerson("self", 25)입니다.
- 벽과 바닥(solid, oneway)은 어느 축으로든 기울일 수 있습니다. 화면 끝이 없으므로 떨어진 것은 y로 확인합니다. 예) this.onWhen(function() -> bool { return this.y < -500 }, ...)
- "2D."라고 적힌 것은 쓰지 않습니다.

# Mika 언어
- 숫자는 float(3.5)와 int(3). 섞어 계산하면 float이고, float을 int에 넣을 때는 int(값)으로 바꿉니다. 목록 번호는 int입니다. 나머지는 int끼리 %로 구합니다.
- 목록: list<float> this.xs = []   push(v) pop() pop(0) insert(0, v) remove(v) clear() sort() reverse() len()   v in xs   xs[i]   xs[-1]   xs[1:3]   filter(function(float v) -> bool { return v > 1.0 })
- 사전: dict<string:float> this.price = {"검": 10.0, "활": 20.0}   price["검"]   price.get("창", 0.0)   "창" in price   remove(키) keys() len()
- 목록과 사전을 적을 때 float은 10이 아니라 10.0으로 씁니다. 없는 번호나 없는 키를 읽으면 그 이벤트가 멈추므로 먼저 len()이나 in으로 확인합니다.
- 글: s.len() s.split(",") ", ".join(목록) s.replace(a, b) s.indexOf(a) s.startsWith(a) s.trim() s[0:3]   "${this.text(값)}점"
- 반복: for v in xs { }   for i in (0..xs.len() - 1) { }  범위는 양쪽 끝을 모두 포함하고, 0..-1은 돌지 않습니다.   while (조건) { }   break continue
- 조건: if (a && !b || c) { } else if (d) { } else { }   값 고르기: 조건 ? a : b (목록과 사전에는 쓸 수 없습니다)
- 도우미 클래스와 함수는 오브젝트 파일의 class 바깥에 씁니다. 적, 총알, 벽처럼 많은 것을 오브젝트 하나가 직접 다룰 때 좋습니다. 그런 함수 안에는 this가 없으므로 필요한 값을 인자로 넘깁니다.
class Wave {
    function init(string kind, float at) {
        string this.kind = kind
        float this.at = at
    }
}
  list<Wave> this.waves = [Wave("벌", 1.0), Wave("곰", 5.0)]   Wave first = this.waves[0]   Wave none = null   none == null
- 클래스로 만든 것끼리는 ==로 비교할 수 없습니다. 번호를 붙여 번호로 비교합니다.
- project.mika에는 settings와 Vars만 둡니다. 함수나 클래스를 더하지 않습니다.
- 상속받은 함수와 이름이 같은 함수를 만들면 받는 값과 결과의 종류가 같아야 합니다. 되도록 다른 이름을 씁니다.
- 파일, 인터넷, 다른 프로그램, extern은 쓰지 않습니다. 저장은 this.saveData와 this.saveText로 합니다.

# 자주 쓰는 방법
- 오브젝트끼리 값을 주고받기: 함께 쓰는 값은 this.vars, 한 번 알리는 것은 sendValueTo("적", "맞음", 2), 가까운 것의 속성은 this.other("플레이어").x. 신호는 숨어 있는 원본에게도 갑니다.
- 만들어진 것마다 다르게: spawn 바로 앞에 this.vars.foeKind = 2 처럼 적어 두고, 적의 init에서 float this.kind = this.vars.foeKind 로 받아 둡니다. onClone에서 읽으면 잇달아 만들었을 때 모두 마지막 값을 읽습니다.
- 큰 맵: 글로 그린 지도를 줄바꿈으로 이어 두고 placeMap으로 글자마다 오브젝트를 놓습니다. 화면보다 큰 맵은 cameraFollow와 cameraBounds를 함께 씁니다. 구간마다 배경, 적, 장치가 달라지게 합니다.
- 메뉴, 이야기, 게임, 끝 화면은 장면을 나누거나 this.vars.mode 하나로 나눕니다. 장면을 나누면 goToScene으로 갑니다.
- 마우스로 둘러보기(1인칭): 매 틱 float dx = this.mouseX() 를 읽고 바로 this.moveMouse(0, 0)으로 가운데로 돌려놓으면 dx가 움직인 양입니다. 얼마든지 돌 수 있습니다. 메뉴에서는 돌려놓지 않습니다. 시험할 때 mouse:10:0@0-1 은 매 틱 10만큼 움직인 것이 됩니다.
- 각도는 모두 도입니다. this.sin(90)은 1입니다.
- 오브젝트는 한 장면에 1000개까지입니다. 많이 나오는 것은 화면을 벗어나면 없애거나 다시 씁니다.

# 떼어 둔 블록
사용자가 블록 화면에서 이벤트에 붙이지 않고 따로 둔 것은 클래스 안에 주석으로 남습니다. 실행되지 않습니다. 고치거나 지우지 마세요.
    // [떼어 둔 블록]
    // this.hide()
    // this.wait(1)

    // [떼어 둔 값]
    // this.x > 0
첫 줄이 표시이고 이어지는 // 줄이 내용입니다. 블록 화면에서의 자리는 _scene.mika에 적힙니다.

