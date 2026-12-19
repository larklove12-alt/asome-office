#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
pattern_templates.py -> patterns.json 으로 내보내고,
index.html 안의 내장 폴백(/*<PATTERNS_FALLBACK>*/ ... /*</PATTERNS_FALLBACK>*/)도 함께 갱신한다.

사용:  python3 build_patterns.py
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pattern_templates as pt  # noqa: E402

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
    "{model}", "{modelTitle}", "{modelShort}", "{modelFull}", "{speed}", "{price}", "{priceNum}", "{priceShort}",
    "{altModelTitle}", "{altIndustry}", "{altPrice}", "{altSpeed}", "{altOut1}", "{altOut2}",
    "{out1}", "{out2}", "{out3}", "{out4}", "{peak}", "{space}", "{scene}", "{volume}", "{memoBlock}",
}


def check():
    problems = []
    ids = [p["id"] for p in pt.PATTERNS]
    tids = [t["id"] for t in pt.TITLES]
    for i in range(1, 17):
        if f"P{i}" not in ids:
            problems.append(f"P{i} 누락")
        if f"T{i}" not in tids:
            problems.append(f"T{i} 누락")
    for p in pt.PATTERNS:
        text = p.get("template", "")
        for label, rx in FORBIDDEN_RX:
            if re.search(rx, text):
                problems.append(f"{p['id']} 본문에 금지어 '{label}'")
        if p.get("weightAllowed") is False and "140kg" in text:
            problems.append(f"{p['id']} 는 무게 금지인데 140kg 포함")
        if text.count("140kg") > 1:
            problems.append(f"{p['id']} 무게 2회 이상")
        for m in re.findall(r"\{[a-zA-Z0-9_]+\}", text):
            if m not in ALLOWED_TOKENS:
                problems.append(f"{p['id']} 알 수 없는 토큰 {m}")
        # 문단 250자 초과 점검 (표 블록은 제외)
        for para in re.split(r"\n\s*\n", text):
            if para.lstrip().startswith("|"):
                continue
            if len(para.replace("\n", " ")) > 250:
                problems.append(f"{p['id']} 250자 초과 문단: {para[:30]}... ({len(para)})")
        if "전남·광주" not in text:
            problems.append(f"{p['id']} 필수 표기 '전남·광주' 누락")
        if "흑백 3,000매" not in text or "컬러 300매" not in text:
            problems.append(f"{p['id']} 기본 제공량(흑백 3,000매·컬러 300매) 누락")
        if "062-573-0192" not in text:
            problems.append(f"{p['id']} CTA 전화번호 누락")
    for t in pt.TITLES:
        for v in t["variants"]:
            for m in re.findall(r"\{[a-zA-Z0-9_]+\}", v):
                if m not in ALLOWED_TOKENS:
                    problems.append(f"{t['id']} 알 수 없는 토큰 {m}")
            for label, rx in FORBIDDEN_RX:
                if re.search(rx, v):
                    problems.append(f"{t['id']} 제목에 금지어 '{label}': {v}")
    return problems


def main():
    problems = check()
    if problems:
        print("점검 경고:")
        for p in problems:
            print(" -", p)
    data = pt.DATA
    js = json.dumps(data, ensure_ascii=False, indent=2)
    out = os.path.join(HERE, "patterns.json")
    with open(out, "w", encoding="utf-8") as f:
        f.write(js + "\n")
    print("patterns.json 작성:", len(js.encode("utf-8")), "bytes ·",
          f"P{len(data['patterns'])}개 · T{len(data['titles'])}개")
    for p in pt.PATTERNS:
        tpl = p["template"]
        print(f"  {p['id']} {p['name']}: 템플릿 {len(tpl)}자 · 사진 토큰 {tpl.count('[[P]]') + tpl.count('[사진 ')}")
    idx = os.path.join(HERE, "index.html")
    if os.path.exists(idx):
        html = open(idx, encoding="utf-8").read()
        compact = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
        pat = re.compile(r"/\*<PATTERNS_FALLBACK>\*/.*?/\*</PATTERNS_FALLBACK>\*/", re.S)
        if pat.search(html):
            html = pat.sub(lambda _m: "/*<PATTERNS_FALLBACK>*/" + compact + "/*</PATTERNS_FALLBACK>*/", html, count=1)
            open(idx, "w", encoding="utf-8").write(html)
            print("index.html 내장 폴백 갱신 완료")
        else:
            print("index.html 에 폴백 마커가 없어 건너뜀")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
