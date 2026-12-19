# 어썸오피스 블로그 원고·사진 도구

주소: `https://asome.co.kr/blog-tool/` (통합 포털 `https://asome.co.kr/1/` 의 **✍️ 블로그 도구** 탭에서도 열림)

- `index.html` — 단일 HTML 앱. 사진 모자이크·순서 정리 → 블로그 원고 생성 → 원고 복사 / `.txt` / **원고+사진 ZIP** 내보내기.
  - 외부 서버·API 키·CDN 없이 동작(ZIP도 순수 JS로 생성). 인터넷이 끊겨도 내장 폴백 데이터로 원고 생성 가능.
  - 사진은 브라우저 안에서만 처리되며 어디에도 전송되지 않습니다. 긴 변 1200px로 정리해 JPEG(품질 0.9)로 내보냅니다.
  - 모자이크 원칙: **거래처·주변 상호·개인정보만 가림. 어썸오피스 스티커·전화번호는 가리지 않음.**
- `patterns.json` — 패턴(P1~P16)·제목 공식(T1~T16)·로테이션 데이터. 앱은 시작할 때
  `fetch('./patterns.json?v=' + Date.now())` 로 읽고, 실패하면 `index.html` 안에 내장된 같은 데이터(폴백)를 씁니다.
- `pattern_templates.py` — 위 데이터의 원본(사람이 고치기 쉬운 형태). `python3 build_patterns.py` 를 실행하면
  `patterns.json` 과 `index.html` 내장 폴백을 함께 다시 씁니다.
- `build_patterns.py` — 빌드 + 자동 점검(금지어·토큰·250자 문단·필수 표기).

## 매일 학습 스케줄과의 연동 (2026-12-19 지수님 지시)

매일 오전 10:30 `📚-전국-상위-복사기-블로그-매일-학습` 이 새 패턴·제목 공식을 발굴하면
`downloads/awesome-office/블로그_패턴_로테이션_가이드.md` 에 반영하는 것과 함께 **이 폴더의 `patterns.json`** 에
새 항목을 추가하고 `git commit && git push` 하면, 블로그 도구를 고치지 않아도 다음 접속부터 바로 목록에 뜹니다.

### 새 패턴을 추가하는 법 — `patterns.json` 의 `patterns[]` 에 객체 하나 추가

```json
{
  "id": "P17",
  "name": "패턴 이름",
  "summary": "한 줄 정의",
  "length": "1,800~2,200자",
  "photos": "4~6장",
  "photoMin": 4,
  "photoDefault": 5,
  "defaultTitle": "T17",
  "fit": "잘 맞는 업종",
  "tone": "문체 한 줄",
  "subheadings": ["소제목1", "소제목2"],
  "cautions": ["조심할 것 1", "조심할 것 2"],
  "weightAllowed": false,
  "skeleton": ["섹션 제목 또는 한 줄", "..."],
  "template": "본문 템플릿 (선택 — 있으면 이걸로 원고를 만든다)"
}
```

- `template` 이 있으면 그것을, 없으면 `skeleton[]` → `subheadings[]` → 기본 섹션 순으로 자동 원고를 만듭니다.
  새 패턴도 **추가만 하면** 도구의 패턴 선택 목록과 '오늘 추천 패턴'에 자동으로 들어갑니다.
- 템플릿에서 쓸 수 있는 자리표시자:
  `{region}` `{district}` `{industry}` `{kw}` `{kw2}` `{model}` `{modelTitle}` `{modelShort}` `{modelFull}`
  `{speed}` `{speedNum}` `{price}` `{priceNum}` `{priceShort}` `{altModelTitle}` `{altModelShort}` `{altIndustry}` `{altPrice}` `{altSpeed}`
  `{altOut1}` `{altOut2}` `{out1}`~`{out4}` `{peak}` `{space}` `{scene}` `{volume}` `{memoBlock}`
  사진 위치는 `[사진 1]`, `[사진 2]` … 처럼 쓰면 올린 사진 장수에 맞춰 자동으로 번호를 다시 매기고 남는 자리는 지웁니다.
- `weightAllowed:false` — 이 패턴에서 무게(약 140kg)를 쓰지 않는다는 표시(자동 검사기가 경고).
- `photoMin`/`photoDefault` — 권장 최소 사진 수 / 사진이 없을 때 `[사진 N]` 기본 개수.
- 같은 파일 `titles[]` 에 새 제목 공식을 추가:

```json
{
  "id": "T17",
  "name": "제목 공식 이름",
  "patterns": ["P17"],
  "rule": "규칙 한 줄 (주의사항 포함)",
  "variants": ["제목안 1 자리표시자 포함", "제목안 2", "제목안 3"]
}
```

- `rotation` 배열(패턴 id 순서)에 새 id를 넣으면 '오늘 추천' 로테이션에도 반영됩니다.
- `updatedAt` 을 오늘 날짜(`YYYY-MM-DD`)로 갱신하세요.
- 추가 후 `python3 build_patterns.py` 를 실행하면 `patterns.json` 은 그대로 두고(덮어쓰지 않음) 문법·금지어·토큰 자동 점검과
  `index.html` 내장 폴백 갱신만 합니다. (스케줄이 `python3` 까지 못 돌리면 `patterns.json` 만 고쳐 push 해도 실서버는 즉시 반영됨)

## 손으로 다시 빌드할 때

```bash
cd work/asome-office/blog-tool
python3 build_patterns.py                  # patterns.json 점검 + index.html 내장 폴백 갱신 (patterns.json 은 유지)
python3 build_patterns.py --from-templates # pattern_templates.py 원본에서 patterns.json 을 새로 만들 때만
```
