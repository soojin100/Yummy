# -*- coding: utf-8 -*-
"""
기존 Unity JSON -> Excel(.xlsx) 역변환 (저작용 템플릿 생성).

사용법:
    python json_to_excel.py --src "C:/Lecture/Unity/Yummy/Assets/Resources/Tables" --out GameData.xlsx

- schema.py 의 각 테이블에 대해 시트를 하나씩 만든다.
- 1행: 헤더(필드명), 2행: 타입 힌트(저자 참고용 — 변환기는 무시), 3행~: 데이터.
- 해당 JSON 파일이 없으면(예: DialogueTable) 헤더/타입행 + 예시행만 넣는다.
- 왕복 검증: 생성된 xlsx 를 excel_to_json 으로 되돌리면 원본 JSON 과 동일해야 한다.
"""
import argparse
import io
import json
import os
import sys

import openpyxl
from openpyxl.styles import Font, PatternFill, Alignment

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import schema  # noqa: E402

HEADER_FILL = PatternFill("solid", fgColor="2E5D8C")
TYPE_FILL = PatternFill("solid", fgColor="E8EEF5")
HEADER_FONT = Font(color="FFFFFF", bold=True)
TYPE_FONT = Font(color="55606B", italic=True, size=9)

# 대화 테이블 예시 데이터 (신규 설계이므로 샘플 제공)
DIALOGUE_SAMPLE = [
    {"id": "intro_01", "group": "intro", "order": 1, "speaker": "햄스터",
     "line": "드디어 우리 떡집 문을 여는구나!", "emotion": "happy", "next": ""},
    {"id": "intro_02", "group": "intro", "order": 2, "speaker": "고양이",
     "line": "첫 손님이 오기 전에\n재료부터 채워두자.", "emotion": "normal", "next": ""},
    {"id": "intro_03", "group": "intro", "order": 3, "speaker": "햄스터",
     "line": "좋아, 백설기부터 쪄보자!", "emotion": "excited", "next": ""},
]


def _type_hint(ctype, opts):
    if ctype == "enum":
        return "enum:" + "|".join(opts.get("allowed", []))
    return ctype


def _load_rows(src_dir, table):
    path = os.path.join(src_dir, table["json"] + ".json")
    if not os.path.isfile(path):
        return None
    with io.open(path, "r", encoding="utf-8-sig") as f:
        data = json.load(f)
    return data.get("Rows", [])


def build_workbook(src_dir, out_path):
    wb = openpyxl.Workbook()
    wb.remove(wb.active)

    for table in schema.TABLES:
        ws = wb.create_sheet(title=table["sheet"])
        cols = table["columns"]

        # 1행 헤더
        for ci, (name, ctype, opts) in enumerate(cols, start=1):
            c = ws.cell(row=1, column=ci, value=name)
            c.fill = HEADER_FILL
            c.font = HEADER_FONT
            c.alignment = Alignment(vertical="center")
        # 2행 타입 힌트
        for ci, (name, ctype, opts) in enumerate(cols, start=1):
            c = ws.cell(row=2, column=ci, value=_type_hint(ctype, opts))
            c.fill = TYPE_FILL
            c.font = TYPE_FONT

        rows = _load_rows(src_dir, table)
        if rows is None:
            rows = DIALOGUE_SAMPLE if table["sheet"] == "DialogueTable" else []

        # 3행~ 데이터
        for ri, row in enumerate(rows, start=3):
            for ci, (name, ctype, opts) in enumerate(cols, start=1):
                val = row.get(name, opts.get("default", ""))
                cell = ws.cell(row=ri, column=ci, value=val)
                if isinstance(val, str) and "\n" in val:
                    cell.alignment = Alignment(wrap_text=True, vertical="top")

        # 틀 고정(헤더+타입행) & 열 너비
        ws.freeze_panes = "A3"
        for ci, (name, ctype, opts) in enumerate(cols, start=1):
            width = max(10, min(40, len(name) + 4))
            if name in ("line", "Name", "displayName", "key"):
                width = 32
            ws.column_dimensions[openpyxl.utils.get_column_letter(ci)].width = width

    wb.save(out_path)
    print(f"템플릿 생성 완료: {out_path}")
    print("시트:", ", ".join(t["sheet"] for t in schema.TABLES))


def main(argv=None):
    p = argparse.ArgumentParser(description="Unity JSON -> Excel 템플릿 생성")
    p.add_argument("--src", required=True, help="JSON 폴더 (Assets/Resources/Tables)")
    p.add_argument("--out", default="GameData.xlsx", help="출력 .xlsx 경로")
    args = p.parse_args(argv)
    build_workbook(os.path.abspath(args.src), os.path.abspath(args.out))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
