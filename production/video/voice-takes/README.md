# 목소리 후보 (2026-11-28, ElevenLabs, 무료 계정)

- 목소리: **David Ashby - Soft and Deadpan**(미국 영어 남자), 모델 Eleven v4
- 입력 문장
  - `[groggy] [whispers] Where... [long pause] am I?`
  - `[whispers] [uncertain] It was all... a dream...?`
- `*_takeN.mp3` = ElevenLabs 원본, `*_takeN_proc.wav` = 앞뒤 무음 자름 + 크기 맞춤(최고 -3dB 안팎). 엔딩 대사는 옛 TV처럼 220Hz 아래·5.2kHz 위를 깎음.
- 게임에 넣은 것(기본): `where_take2_proc.wav` → `Assets/Audio/Game/voice_where.wav`(IntroMonologue.voice), `dream_take1_loud.wav`(dream_take1_proc를 -18.5 LUFS로 키움, 사용자 요청 "엔딩 멘트가 조금 작다") → `Assets/Audio/Game/voice_dream.wav`(HiddenEnding.finalVoice)
- 다른 테이크로 바꾸려면 그 `_proc.wav`를 위 파일 이름으로 덮어쓰면 된다(연결은 그대로).
- 무료 플랜 생성물: 발표 영상 등 비상업 용도. 게임을 출시할 때는 유료 플랜으로 다시 생성해야 한다.
