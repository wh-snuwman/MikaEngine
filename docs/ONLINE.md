# 온라인 기능

## 블록 (통신 탭)

`import` 없이 씁니다. 게임 하나에 연결은 하나입니다.

| 블록 | 코드 |
| --- | --- |
| 서버 열기 (이 컴퓨터만 / 모두에게) | `this.netHost(7777)`, `this.netHostPublic(7777)` |
| 서버에 접속 | `this.netJoin("127.0.0.1", 7777)` |
| **암호화** 서버 열기, 접속 | `this.netHostSecure(7777)`, `this.netJoinSecure(주소, 7777, 코드)` |
| 접속 코드 (서버에서) | `netCode` |
| 공인 인증서 서버, 접속 | `this.netHostDomain(443, "example.com")`, `this.netJoin("wss://example.com", 443)` |
| 접속되면, 연결이 끊기면 | `this.onNetJoin(...)`, `this.onNetLeave(...)` |
| 통신 이름을 받으면 | `this.onNetMessage("인사", ...)` |
| 보내기, 보낸 손님에게, 보낸 손님 빼고 | `this.netSend`, `netReply`, `netOthers` (이름, 내용) |
| 통신 끝내기 | `this.netClose()` |
| 웹에서 가져오기, 보내기, 답이 오면 | `this.netGet(url)`, `netPost(url, 글)`, `onNetWeb(...)` |
| 값 | 받은 글, 보낸 손님, 접속한 수, 연결되었는가, 통신 문제, 웹 상태 번호 (`netData netWho netCount netOnline netError netStatus`) |

## 블록 (고급 통신 탭)

| 블록 | 코드 |
| --- | --- |
| 내 위치 나누기 (매 프레임) | `this.netShare()` |
| 다른 손님을 그 모습으로 보이기 | `this.netGhost("친구")` |
| 방에 넣기, 방에 보내기 | `this.netRoomJoin("1")`, `this.netRoomSend("1", 이름, 내용)` |
| 번호로 보내기, 내보내기 | `this.netSendTo(1, 이름, 내용)`, `this.netKick(1)` |
| 묶음에 담기, 보내기, 읽기 | `this.netPut("hp", "7")`, `this.netSendBag("state")`, `this.netField("hp")` |
| 웹 서버, 요청이 오면, 답하기 | `this.netWebOpen(8080)`, `this.onNetRequest(...)`, `this.netAnswer(200, 글)` |
| TCP | `this.netHostTcp(7777)`, `this.netJoinTcp("127.0.0.1", 7777)` |
| UDP | `this.netUdp(7778)`, `this.netUdpPublic(7778)`, `this.netUdpSend(주소, 포트, 이름, 내용)` |
| 값 | `netRoom netRoomCount netPath netQuery netAddress netPort` |

**함께 움직이기:** 새 프로젝트 "서버"를 실행하고, 예제 "함께 움직이기"를 exe로 빌드해 두 개 켭니다. 서버가 위치를 알아서 전합니다. "친구" 오브젝트는 다른 손님의 모습이며 조작 코드를 넣지 않습니다. 위치는 손님이 보낸 값 그대로라서 속임수를 막지 못합니다.

**저장하기:** 서버가 플레이어와 점수를 저장하고 찾는 블록은 DB 탭에 있습니다. [DB](DATABASE.md)를 참고하세요.

- 웹 서버는 이 컴퓨터에서만 열리고 5초 안에 답해야 합니다. "웹 요청이 오면"에서는 기다리지 말고 바로 답합니다.

## 코드 (`import MikaNet`)

코드 블록에서 씁니다. 통신은 뒤에서 하므로 게임이 멈추지 않습니다. 온 것은 매 틱 `events()`로 꺼냅니다.

## 시작하기

1. 새 프로젝트에서 **서버**를 고르고 실행합니다. 7777번 포트에서 손님을 기다립니다.
2. 다른 창에서 **예제에서 시작 > 서버에 접속**을 열고 실행합니다. 스페이스를 누르면 서버에 인사가 갑니다.

같은 컴퓨터가 아니면 서버는 `host`를 `hostPublic`으로 바꾸고, 손님은 `127.0.0.1`을 서버 컴퓨터의 주소로 바꿉니다.

## 함수

| 하는 일 | 코드 |
| --- | --- |
| 서버 열기 (이 컴퓨터만) | `MikaNet.host(7777) else return` |
| 서버 열기 (다른 컴퓨터도) | `MikaNet.hostPublic(7777) else return` |
| 서버에 접속 | `MikaNet.join("127.0.0.1", 7777)` |
| 웹소켓 주소에 접속 | `MikaNet.connect("wss://...")` |
| 온 것 꺼내기 | `for e in server.events()` / `for e in link.events()` |
| 보내기 (손님) | `link.send("이름", "내용")`, 글 그대로 `link.sendRaw("...")` |
| 보내기 (서버) | `server.send(번호, 이름, 내용)`, `sendAll`, `sendOthers(뺄번호, ...)` |
| 손님 관리 | `server.count()`, `server.ids()`, `server.kick(번호)` |
| 상태 | `link.connected()`, `link.closed`, `link.error`, `server.port` |
| 닫기 | `close()` |
| 줄 단위 TCP | `MikaNet.hostTcp("127.0.0.1", 포트)`, `MikaNet.joinTcp(주소, 포트)` |
| UDP | `MikaNet.udp("127.0.0.1", 0)`, `send(주소, 포트, 이름, 내용)`, `events()` |
| 웹 요청 | `MikaNet.get(url)`, `post(url, 글)`, `postJson(url, 글)`, `request(방법, url, 헤더, 글)` |
| 웹 서버 | `MikaNet.web("127.0.0.1", 8080, handle) else return` |
| 주소 글자 | `MikaNet.encode(글)`, `decode(글)` |

`events()`가 주는 것: `kind`(`"join"` `"message"` `"leave"`), `who`(손님 번호), `name`, `data`, `number()`. UDP는 `host`, `port`도 있습니다.

웹 요청은 바로 답이 오지 않습니다.

```
MikaNet.Reply r = MikaNet.get("https://example.com/")
while (!r.done()) { this.tick() }
if (r.ok()) { print(r.body) } else { print(r.status, r.error) }
```

웹 서버의 처리 함수는 클래스 밖에 둡니다.

```
from http import Request
function handle(Request req) {
    req.respond(200, "안녕 ${req.path}") else return
}
```

여러 값을 한 번에 보낼 때는 `import json`의 `json.stringify`, `json.parse`를 씁니다.

## 지켜야 할 것

- 손님이 보낸 값은 믿지 않습니다. 점수나 위치의 규칙은 서버가 확인합니다.
- 다른 컴퓨터와는 **암호화 서버**를 씁니다. 서버가 열릴 때마다 새 접속 코드가 생기고, 손님은 그 코드의 서버에만 접속합니다.
  코드는 서버를 확인하는 것이지 손님을 가리는 암호가 아닙니다. 주소를 아는 누구나 접속할 수 있습니다.
- `netHost`, `netHostPublic`, `netJoin`(wss:// 제외), TCP, UDP, 웹 서버는 암호화하지 않습니다. 믿는 내부망에서만 씁니다.
- 로그인은 직접 만듭니다. 아래 "로그인 만들기"를 보세요. 코드 `import MikaNet`에서는 `hostSecure(포트)`, `server.code`, `joinSecure(주소, 포트, 코드)`, `hostDomain(포트, 도메인)`.
- 손님 수에는 제한이 없습니다. 이 컴퓨터 안에서 3000명까지 접속해 보았습니다. 실제 한계는 컴퓨터와 인터넷 속도가 정합니다.
  위치 동기화는 같은 방의 모두에게 보내므로 사람이 많으면 방을 나눕니다.
- 글 하나는 65536자까지입니다. 넘으면 그 연결을 끊습니다. 보낸 것을 받아 가지 않는 손님은 약 400만 자가 쌓이면 끊습니다. 그동안 서버와 다른 손님은 멈추지 않습니다.

## 서버 지키기

서버에서 씁니다. 서버를 열기 전에 정해도 됩니다. 0이면 제한이 없습니다.

| 블록 | 코드 | 정하지 않으면 |
|---|---|---|
| 최대 접속 인원 | `this.netLimit(100)` | 제한 없음 |
| 한 주소에서 몇 명까지 접속 | `this.netAddressLimit(10)` | 100명. 이 컴퓨터는 세지 않음 |
| 클라이언트마다 1초에 메시지 몇 개까지 | `this.netRate(100)` | 500개. 넘친 것은 천천히 받음 |
| 위치 동기화 최대 속도 | `this.netSpeed(600)` | 보지 않음 |
| 클라이언트 차단 | `this.netBan(this.netWho())` | 서버를 닫을 때까지 같은 주소를 막음 |

이것으로 막는 것은 도배와 자리 차지, 순간 이동입니다. 점수, 체력, 아이템, 명중은 게임마다 규칙이 다르므로 서버의 블록에서 직접 계산합니다.
손님은 "점수 100점"이 아니라 "공격했다"를 보내고, 서버가 맞았는지 보고 점수를 올립니다. 인터넷 회선을 통째로 막는 공격(DDoS)은 게임이 막을 수 없습니다.

## 로그인 만들기

서버 오브젝트의 코드에서 `crypto`와 DB를 씁니다. 비밀번호는 `crypto.hashPassword`가 만든 글만 저장하고, 반드시 **암호화 서버**에서 받습니다.
계산이 일부러 느리므로(약 0.15초) `async`로 뒤에서 하고, 결과를 목록에 넣어 `onUpdate`에서 꺼내 씁니다.

```
import crypto

// init에서: list<string> this.done = [] 와 dict<int:string> this.who = {}
function check(float who, string name, string pass, string saved) -> void {
    bool good = crypto.checkPassword(pass, saved)      // 먼저 계산하고
    this.done.push("${int(who)}|${name}|${good ? "1" : "0"}")   // 그다음에 넣는다
}
// onStart에서: 표 "계정"에 글 열 "이름", "비밀"
this.onNetMessage("login", function() -> void {
    this.dbFind("계정", "이름", "=", this.netField("name"))
    if (this.dbFound() == 1) {
        async this.check(this.netWho(), this.netField("name"), this.netField("pass"), this.dbGet(1, "비밀"))
    } else { this.netReply("result", "no") }
})
```

- 로그인한 손님의 번호와 이름을 `this.who`에 적어 두고, 다른 메시지는 여기에 있는 손님의 것만 처리합니다. 손님이 보낸 이름은 믿지 않습니다.
- 나가면 `this.who`에서 지웁니다. 틀린 횟수를 세어 5번쯤이면 `netKick`이나 `netBan`을 합니다.
- 남의 게임이 `MikaNet`이나 접속을 시작하는 통신 블록을 쓰면 편집기가 불러올 때 알립니다.
- `var s = 조건 ? MikaNet.host(1) : MikaNet.host(2)`처럼 `?:`에 넣은 실패는 `s`에 담기지 않고 그 줄에서 바로 오류가 됩니다. 실패를 처리하려면 `if`로 나눠 씁니다.
