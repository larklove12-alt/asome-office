#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
블로그 도구 데이터 점검·폴백 갱신 스크립트

기본 실행:  python3 build_patterns.py
  · patterns.json (실서버 자동 반영용 데이터, 원본) 을 읽어 금지어·토큰·문단 길이를 점검하고
  · index.html 안의 내장 폴백(/*<PATTERNS_FALLBACK>*/ ... )을 patterns.json 내용으로 갱신한다.
  · patterns.json 은 건드리지 않는다. → 매일 학습 스케줄이 patterns.json 만 고쳐 push 해도 안전.

템플릿 원본에서 다시 만들 때:  python3 build_patterns.py --from-templates
  · pattern_templates.py -> patterns.json 을 새로 쓰고, 같은 점검 후 index.html 폴백도 갱신한다.
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

# 금지어 (제목·본문 검사용 정규식). '전남·광주 전 지역'은 허용, '광주 전 지역' 단독은 금지.
FORBIDDEN_RX = [
    ("정품", r"정품"),
    ("직접 수입", r"직접\s*수입"),
    ("자체 오버홀", r"오버홀"),
    ("신품", r"신품"),
    ("리퍼", r"리퍼"),
    ("7년 운영", r"7년\s*(운영|이상)"),
    ("어썸오피스 소유권 스티커", r"소유권\s*스티커"),
    ("당일 신속 A/S", r"당일\s*신속|신속\s*A/S"),
    ("동종 업체 공급", r"동종\s*(업체|사무기기)"),
    ("카카오톡 아이디", r"카카오톡\s*아이디|카톡\s*아이디|larklove12"),
    ("손수레", r"손수레"),
    ("광주 전 지역", r"(?:^|[^·\s])\s*광주\s*전\s*지역"),
    ("3년 약정 총액", r"약정\s*총액|3년\s*총액"),
]

ALLOWED_TOKENS = {
    "{region}", "{district}", "{industry}", "{kw}", "{kw2}",
    "{model}", "{modelTitle}", "{modelShort}", "{modelFull}", "{speed}", "{speedNum}", "{price}", "{priceNum}", "{priceShort}",
    "{altModelTitle}", "{altModelShort}", "{altIndustry}", "{altPrice}", "{altSpeed}", "{altOut1}", "{altOut2}",
    "{out1}", "{out2}", "{out3}", "{out4}", "{peak}", "{space}", "{scene}", "{volume}", "{memoBlock}",
}


def validate(data):
    problems = []
    patterns = data.get("patterns") or []
    titles = data.get("titles") or []
    if not isinstance(patterns, list) or not patterns:
        return ["patterns[] 가 비어 있습니다"]
    pids = [p.get("id") for p in patterns]
    tids = [t.get("id") for t in titles]
    if len(pids) != len(set(pids)):
        problems.append("패턴 id 중복이 있습니다")
    if len(tids) != len(set(tids)):
        problems.append("제목 공식 id 중복이 있습니다")
    for i in range(1, 17):
        if f"P{i}" not in pids:
            problems.append(f"P{i} 누락")
        if f"T{i}" not in tids:
            problems.append(f"T{i} 누락")
    for p in patterns:
        pid = p.get("id") or "?"
        if not p.get("name"):
            problems.append(f"{pid} name 누락")
        tpl = p.get("template") or ""
        if not tpl and not (p.get("skeleton") or p.get("subheadings")):
            problems.append(f"{pid} template·skeleton·subheadings 가 모두 없습니다")
        if tpl:
            for label, rx in FORBIDDEN_RX:
                if re.search(rx, tpl):
                    problems.append(f"{pid} 본문에 금지어 '{label}'")
            if p.get("weightAllowed") is False and "140kg" in tpl:
                problems.append(f"{pid} 는 무게 금지인데 140kg 포함")
            if tpl.count("140kg") > 1:
                problems.append(f"{pid} 무게 2회 이상")
            for m in re.findall(r"\{[a-zA-Z0-9_]+\}", tpl):
                if m not in ALLOWED_TOKENS:
                    problems.append(f"{pid} 알 수 없는 토큰 {m}")
            for para in re.split(r"\n\s*\n", tpl):
                if para.lstrip().startswith("|"):
                    continue
                if len(para.replace("\n", " ")) > 250:
                    problems.append(f"{pid} 250자 초과 문단: {para[:30]}... ({len(para)})")
            if "전남·광주" not in tpl:
                problems.append(f"{pid} 필수 표기 '전남·광주' 누락")
            if "흑백 3,000매" not in tpl or "컬러 300매" not in tpl:
                problems.append(f"{pid} 기본 제공량(흑백 3,000매·컬러 300매) 누락")
            if "062-573-0192" not in tpl:
                problems.append(f"{pid} CTA 전화번호 누락")
    for t in titles:
        tid = t.get("id") or "?"
        variants = t.get("variants") or []
        if not variants:
            problems.append(f"{tid} variants 가 비어 있습니다")
        for v in variants:
            for m in re.findall(r"\{[a-zA-Z0-9_]+\}", v):
                if m not in ALLOWED_TOKENS:
                    problems.append(f"{tid} 알 수 없는 토큰 {m}")
            for label, rx in FORBIDDEN_RX:
                if re.search(rx, v):
                    problems.append(f"{tid} 제목에 금지어 '{label}': {v}")
    return problems


def inject_fallback(html, data):
    compact = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
    pat = re.compile(r"/\*<PATTERNS_FALLBACK>\*/.*?/\*</PATTERNS_FALLBACK>\*/", re.S)
    if not pat.search(html):
        return html, False
    return pat.sub(lambda _m: "/*<PATTERNS_FALLBACK>*/" + compact + "/*</PATTERNS_FALLBACK>*/", html, count=1), True


def main():
    from_templates = "--from-templates" in sys.argv[1:]
    out_json = os.path.join(HERE, "patterns.json")
    idx = os.path.join(HERE, "index.html")

    if from_templates:
        import pattern_templates as pt  # noqa: E402
        data = pt.DATA
        js = json.dumps(data, ensure_ascii=False, indent=2)
        with open(out_json, "w", encoding="utf-8") as f:
            f.write(js + "\n")
        print("pattern_templates.py -> patterns.json 작성:", len(js.encode("utf-8")), "bytes")
    else:
        with open(out_json, encoding="utf-8") as f:
            data = json.load(f)

    problems = validate(data)
    if problems:
        print("점검 경고:")
        for p in problems:
            print(" -", p)
    print(f"데이터: {data.get('updatedAt')} · 패턴 {len(data.get('patterns', []))}개 · 제목 {len(data.get('titles', []))}개")

    if os.path.exists(idx):
        html = open(idx, encoding="utf-8").read()
        new_html, ok = inject_fallback(html, data)
        if ok:
            open(idx, "w", encoding="utf-8").write(new_html)
            print("index.html 내장 폴백 갱신 완료")
        else:
            print("index.html 에 폴백 마커가 없어 건너뜀")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
