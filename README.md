<p align="center"><img src="production/release/itch/page/banner.png" alt="DEPTH" width="100%"></p>

<p align="center"><b><a href="https://clov04.itch.io/depth">▶ Play on itch.io / itch.io에서 받기</a></b></p>

First-person exploration horror. Find what's strange in an endless dream of pools, and wake up.

---

<a name="english"></a>
<img src="production/release/itch/page/h0_en.png" alt="About" width="100%">

🌐 **English** / [한국어](#한국어)

DEPTH is a first-person exploration horror game. You walk through an endless pool in a dream.
Every room hides something strange. Find it to go on to the next room.

<img src="production/release/itch/page/g_pool.gif" alt="Pool" width="100%">

<img src="production/release/itch/page/h1_en.png" alt="Features" width="100%">

🔍 **Look around** — Search every corner. A closed path will open.<br>
👁 **Keep looking** — Found something strange? Don't look away. Something will react.<br>
🚪 **Room after room** — It starts at a pool. Every room has a different space, light and sound.

<img src="production/release/itch/page/g_corridor.gif" alt="Corridor" width="100%">

<img src="production/release/itch/page/h2_en.png" alt="Save" width="100%">

Press ESC and choose **"Save"** to save the room you are in.
Choose **"Resume"** in the main menu to keep playing from there.

<img src="production/release/itch/page/h3_en.png" alt="Controls" width="100%">

| Key | Action |
|---|---|
| W A S D | Move |
| Mouse | Look |
| Shift | Run |
| ESC | Pause · Save |

<img src="production/release/itch/page/h4_en.png" alt="How to play" width="100%">

Unzip the file and run **DEPTH.exe**. Windows 64-bit only.
Sound is important in this game. Headphones are recommended.

<img src="production/release/itch/page/h5_en.png" alt="Deeper" width="100%">

Each room takes you deeper. Can you wake up this time?

<img src="production/release/itch/page/g_city.gif" alt="City" width="100%">

---

## 한국어

<img src="production/release/itch/page/h0.png" alt="소개" width="100%">

🌐 [English](#english) / **한국어**

DEPTH는 끝없이 이어지는 수영장 꿈속을 걷는 1인칭 탐험 호러 게임이에요. 방마다 어딘가 이상한 점이 숨어 있고, 그걸 찾아야 다음 방으로 넘어갈 수 있어요.

<img src="production/release/itch/page/h1.png" alt="특징" width="100%">

🔍 **둘러보기** — 공간을 꼼꼼히 둘러보면 막혀 있던 길이 열려요.<br>
👁 **오래 바라보기** — 이상한 점을 찾았다면 눈을 떼지 말고 바라보세요. 무언가 반응해요.<br>
🚪 **이어지는 방들** — 수영장에서 시작해 방마다 다른 공간, 다른 빛, 다른 소리가 기다려요.

<img src="production/release/itch/page/h2.png" alt="저장" width="100%">

ESC 메뉴의 **"저장하기"**로 지금 있는 방을 저장하고, 메인 메뉴 **"이어하기"**로 이어서 해요.

<img src="production/release/itch/page/h3.png" alt="조작" width="100%">

| 키 | 동작 |
|---|---|
| W A S D | 이동 |
| 마우스 | 시점 |
| Shift | 달리기 |
| ESC | 일시정지 · 저장 |

<img src="production/release/itch/page/h4.png" alt="실행 방법" width="100%">

압축을 풀고 **DEPTH.exe**를 실행해요. Windows 64비트 전용이에요.
소리가 중요한 게임이라 헤드폰을 권장해요.

<img src="production/release/itch/page/h5.png" alt="더 깊이" width="100%">

방을 하나씩 지날수록 더 깊이 내려가요. 이번엔 깨어날 수 있을까요?

---

## AI 활용과 검증 기록

코드 · 에디터 도구는 Claude Code, 3D 모델 · 2D 이미지 · 효과음은 VARCO, 목소리는 ElevenLabs로 만들었습니다. AI는 화면 캡처로 배치만 확인할 수 있어서, **플레이 · 빌드 확인과 최종 판단은 직접 했습니다.**

### 방별 AI 요청과 수정 내역

| 방 | AI에 요청한 것 | 직접 플레이해 보고 고친 것 |
|---|---|---|
| 인트로 · 새벽 수영장 | 아치로 이어진 4개 공간 생성 도구, 해 높이 · 화면 반사(SSR) 후처리 | 시작할 때 벽 너머 다른 방이 보임 → 벽 16m → 24m, 광선 검사로 재확인 · 멘토 "바깥 빛이 아쉽다" → 해 20° → 32°, SSGI는 차이가 없어 뺌 |
| 수영장 홀 | 그레이박스 맵, 지나오면 뒤가 벽이 되는 통로 | 지붕이 답답함 → 열린 하늘 · 입구 천장 깜빡임(면 겹침) → 천장 범위 축소 |
| 잠긴 샤워실 | 천장으로 거꾸로 솟는 물줄기, HDRP 물 | 11/28 QA → 물줄기를 검붉게, 벽 핏자국을 자리마다 다른 5가지 모양으로 |
| 노란 방 | 키다리 삐에로 풍선 기믹(BalloonFlight), 흔들림(PierrotSway) | 기획 때 자리표시(공 · 검은 판)가 남아 있음 → 숨김 · 빌드에서만 화면이 어지러움 → 노이즈를 1픽셀 입자로 |
| 꽃무늬 복도 | 끝없는 복도, VARCO 문 36개 교체 | 환경음을 다시 고르기로 함 → VARCO Sound 영사기 소리로 교체 |
| 밤의 거실 | TV 속 사람, 브라운관 화면 효과 | TV를 찾고 문 열리기까지 12초 → 2.5초 · 화면이 너무 어두움 → 평균 밝기 0.125 → 0.159 |
| 목각인형 화실 | 뒤돌 때마다 다가오는 인형(DollStepper) | 단위 테스트 4개로 다가오는 단계 확인 · 엔딩 비디오테이프에 화실 장면이 빠짐 → 추가 |
| 파란 침실 | 침대가 바뀌는 디졸브 | 디졸브가 깨져 보임 → 침대는 두고 벽 그림자만 · 형광 파랑 → 채도 낮춤 · 환경음 0.7 → 0.45 |
| 컴퓨터 속 | 거대 커서(VARCO 2D), 클릭 소리 | 다른 방까지 클릭 소리가 들림 → 같은 방에서만 재생, 고치기 전 실패하는 테스트 2개로 확인 |
| 가라앉은 도시 | 물 차오름, 창 속 인외 | 문이 열린 걸 모름 → 문에서 빛기둥 · 사다리가 1.7m 떠 있음 → 벽에 붙임 |
| 천사 방 · 하늘 계단 | 날개 달린 눈(VARCO), 구름, 60칸 계단 | 눈 깜빡일 때 보라색 상자 → 숨은 재질 정리 · 구름이 비어 보임 → 바닥 안개 · 계단이 안 무서움 → 뒤돌면 문이 다가옴 |
| 마지막 수영장 | 마네킹 엔딩, 비디오테이프 돌아보기 | 엔딩이 시작되지 않음 → 밀린 공의 콜라이더가 시선을 가리던 것 수정 · 아래층 소리가 물속처럼 먹먹함 → 물속 판정 깊이 4m 제한 |

### 검증 방법

- **직접 플레이:** 날짜별 피드백 30개 이상을 문서로 정리하고, 고친 뒤 다시 플레이했습니다 ([11/24 피드백 예시](design/art/feedback-2026-11-24.md)).
- **빌드로 확인:** 노이즈 · 첫 화면 끊김처럼 에디터에서 안 보이는 문제는 빌드로 플레이해 찾았습니다.
- **같은 자리 A/B 측정:** GPU 부하가 흔들려 기본 → 바꿈 → 기본을 번갈아 재고, 효과가 확인된 것만 넣었습니다(평균 119~146 → 158~294fps). 84장 화면 비교로 사라지는 곳이 없는지 확인했습니다.
- **단위 테스트:** 응시 판정 · 인형 · 소리 · 언어 설정 등 EditMode 테스트 72개 통과.
- **스크린샷 증거:** [production/qa/evidence](production/qa/evidence)에 고치기 전후 화면을 남겼습니다.

---

<sub>Unity 6 (6000.6.0f1) · HDRP · C# — made by Clov</sub>
