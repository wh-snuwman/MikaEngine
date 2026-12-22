# 프로젝트
project.mika에 게임 이름, 화면 크기, 모든 오브젝트가 함께 쓰는 변수(Vars)가 있습니다. 변수는 float, string, bool, list<float>, list<string> 이고 이름은 영문입니다.
코드에서 게임 변수는 this.vars.score, 오브젝트마다 따로 갖는 변수는 init에서 float this.hp = 3 처럼 만들어 this.hp로 씁니다.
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
- init에서 더 쓸 수 있는 것: this.angle, this.setAlpha(0~100), this.physics = "none"|"body"(중력)|"mover"(벽에 막힘)|"solid"(벽), this.visible = false, this.fixed = true(카메라와 상관없이 화면에 고정. 점수판에 쓴다)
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
- this.onClone(function() -> void { ... }): clone, spawn으로 만들어진 오브젝트에서 실행

# 할 수 있는 일
- this.send(string): 모든 오브젝트에게 보낸다
- this.sendTo(이름, string): 그 이름 또는 #태그인 오브젝트에게만 보낸다
- this.wait(float): 초 단위로 기다린다
- this.tick(): 다음 프레임까지 쉰다
- this.clone(이름): 지금 상태를 물려받은 복제본을 만든다. self는 자기 자신
- this.spawn(이름, float, float): 처음 상태의 오브젝트를 그 자리에 새로 만든다. 총알, 적에 쓴다
- this.destroy(): 게임에서 없앤다
- this.goToScene(string): 변수는 유지된다
- this.restartGame(): 변수까지 초기화하고 첫 장면부터 다시 시작한다
- this.endGame(string): 글을 보여 주고 멈춘다. 클릭이나 스페이스로 다시 시작된다
- this.moveX(float): 오른쪽이 +. body와 mover는 벽에 막힌다
- this.moveY(float): 위쪽이 +. body와 mover는 벽에 막힌다
- this.move(float): dir 방향으로 움직인다. 0 오른쪽, 90 위
- this.goTo(float, float): 가운데가 (0, 0)
- this.goToObject(이름): 오브젝트나 마우스 위치로
- this.glide(float, float, float): 도착할 때까지 이 스크립트가 기다린다
- this.tween(string, float, float, string): 기다리지 않고 부드럽게 바꾼다. x y w h angle alpha scale / linear in out inout back
- this.lookAt(이름): 이동 방향 dir을 그쪽으로 돌린다
- this.follow(이름, float): 한 번에 그만큼 다가간다. 반복 안에서 쓴다
- this.bounceOff(이름): 이동 방향과 속도를 반사한다. 반복 안에서 쓴다
- this.useArrowKeys(float): 한 번 실행하면 계속 적용된다. 0이면 해제
- this.keepInside(): 한 번 실행하면 계속 적용된다
- this.usePlatformer(float, float): 한 번 실행하면 계속 적용된다. physics가 body여야 한다. 점프 15는 약 140 높이
- this.setVelocity(float, float): 프레임마다 움직이는 양
- this.addVelocity(float, float): 밀기, 넉백
- this.setPhysics(string): none, body(중력), mover(벽에 막힘), solid(벽)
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
- this.setSize(float, float): 기준 크기를 바꾼다
- this.setScale(float): 기준 크기가 100
- this.addScale(float): 더하거나 뺀다
- this.setAlpha(float): 0 투명, 100 불투명
- this.setFlip(string): left 또는 right
- this.particles(string, float): 조각이 터진다
- this.playSound(string): jump coin hit win lose click laser powerup
- this.playNote(float, float): 60은 가운데 도, 1마다 반음
- this.cameraFollow(이름): self는 자기 자신
- this.cameraGoTo(float, float): 따라가기를 끄고 옮긴다
- this.cameraZoom(float): 100이 보통
- this.cameraShake(float): 맞았을 때 4~12
- this.setBackground(string): #rrggbb
- this.loadAllSources(): 소스 저장소의 것을 모두 쓸 수 있게 한다
- this.loadSource(string): 그 소스를 쓸 수 있게 한다. 이름이나 번호
- this.saveData(string, float): 게임을 꺼도 남는다. 식에서 loadData(이름, 기본값)으로 읽는다
- this.log(string): 편집기 콘솔에 남긴다

속성(읽고 쓰기): this.x y w h angle dir vx vy. 읽기만: this.onGround, this.visible, this.scale(), this.mouseX(), this.mouseY(), this.mouseDown(), this.time()
값을 주는 함수: this.touching(이름) key("left") pressed("space") distance(이름) angleTo(이름) count(이름) ray(각도, 길이) other(이름).x random(a, b) loadData("best", 0) abs round floor ceil sqrt pow sign min max clamp(v, a, b) lerp(a, b, t) sin(도) cos(도) text(숫자) number(글자)
이름 자리에는 "오브젝트 이름", "#태그", "edge"(화면 끝), "mouse", "self"를 씁니다.
키: left right up down space enter a~z 0~9. 소리: jump coin hit win lose click laser powerup

# 규칙
- 계속 도는 반복은 while (true) { ...; this.tick() } 처럼 한 바퀴마다 this.tick()을 부릅니다. this.tick(), this.wait(), this.glide()는 이벤트 코드와 거기서 부른 함수 안에서만 씁니다.
- 숫자 변수는 float로 만듭니다. 위의 기능으로 되는 일은 위의 기능으로 씁니다. 그래야 사용자가 블록으로도 고칠 수 있습니다. 그 밖의 Mika 코드(클래스, 리스트, 사전, 도우미 함수)도 필요하면 자유롭게 씁니다.
- Mika에는 기본 인자, 함수 오버로딩, 한글 변수 이름이 없습니다. 글과 숫자는 바로 더할 수 없으니 this.text()로 바꿉니다. return; 뒤에 코드가 이어지면 세미콜론을 붙입니다.
- 주인공 조작은 onStart에서 this.usePlatformer(속도, 점프) (physics "body")나 this.useArrowKeys(속도)를 한 번 부르는 것이 좋습니다. 점프 15는 약 140 높이라서 발판 사이는 110 이하로 합니다.
- 계속 나오는 것(총알, 적)은 원본을 this.visible = false로 두고 this.spawn("총알", x, y)로 만듭니다. 만들어진 것의 행동은 onClone에 쓰고, 화면을 벗어나면 this.destroy()를 부릅니다.
- 이기는 조건과 지는 조건을 두고 this.endGame("글")로 끝냅니다. 화면 위 글자는 y 230 근처, 바닥은 y -240 근처가 좋습니다.

