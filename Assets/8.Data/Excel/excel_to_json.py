# -*- coding: utf-8 -*-
"""
Excel(.xlsx) -> Unity JSON 변환기.

사용법:
    python excel_to_json.py GameData.xlsx --out "C:/Lecture/Unity/Yummy/Assets/Resources/Tables"
    python excel_to_json.py GameData.xlsx --out <경로> --watch     # 저장 시 자동 변환

- 워크북의 각 시트를 schema.py 의 정의에 맞춰 검증/형변환하여
  { "Rows": [ ... ] } 형태의 JSON 으로 내보낸다.
- 출력 JSON 은 Unity 의 JsonTableLoader(JsonUtility) 가 그대로 읽을 수 있다.
- --out 을 생략하면 xlsx 와 같은 폴더에 ./out/ 하위로 쓴다(저장소를 건드리지 않음).

표준 라이브러리 + openpyxl 만 사용(watchdog 등 추가 의존성 없음).
"""
import argparse
import io
import json
import os
import sys
import time

import openpyxl

# 다운로드/외부 폴더가 아닌, 이 스크립트 옆 schema.py 를 확실히 import
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import schema  # noqa: E402


class ConvertError(Exception):
    pass


def _is_blank(v):
    return v is None or (isinstance(v, str) and v.strip() == "")


def _coerce(value, ctype, col, opts, sheet, rownum):
    """셀 값을 스키마 타입으로 변환. 실패 시 ConvertError."""
    where = f"[{sheet}] {rownum}행 '{col}'"

    if ctype in ("int",):
        if _is_blank(value):
            raise ConvertError(f"{where}: 정수값이 비어 있습니다.")
        try:
            f = float(value)
        except (TypeError, ValueError):
            raise ConvertError(f"{where}: 정수로 변환할 수 없습니다 ({value!r}).")
        if abs(f - round(f)) > 1e-9:
            raise ConvertError(f"{where}: 정수여야 하는데 소수입니다 ({value!r}).")
        return int(round(f))

    if ctype in ("float", "number"):
        if _is_blank(value):
            raise ConvertError(f"{where}: 숫자값이 비어 있습니다.")
        try:
            f = float(value)
        except (TypeError, ValueError):
            raise ConvertError(f"{where}: 숫자로 변환할 수 없습니다 ({value!r}).")
        if ctype == "number" and f.is_integer():
            return int(f)          # 정수값이면 정수로 (원본 표기 보존)
        return float(f)            # float 은 항상 소수점 유지 (json 이 5.0 으로 출력)

    if ctype == "bool":
        if isinstance(value, bool):
            return value
        s = str(value).strip().lower()
        if s in ("true", "1", "y", "yes", "t", "참", "o"):
            return True
        if s in ("false", "0", "n", "no", "f", "거짓", "x", ""):
            return False
        raise ConvertError(f"{where}: true/false 로 해석할 수 없습니다 ({value!r}).")

    if ctype in ("str", "enum"):
        if _is_blank(value):
            s = opts.get("default", "")
        elif isinstance(value, float) and value.is_integer():
            s = str(int(value))    # 123.0 같은 셀을 "123" 으로
        else:
            s = str(value)
        if ctype == "enum":
            allowed = opts.get("allowed", [])
            if s not in allowed:
                raise ConvertError(
                    f"{where}: 허용되지 않은 값 '{s}'. 가능값: {', '.join(allowed)}")
        return s

    if ctype == "json":
        if _is_blank(value):
            return [] if opts.get("default") == "[]" else {}
        try:
            parsed = json.loads(str(value))
        except (TypeError, ValueError) as exc:
            raise ConvertError(f"{where}: JSON 배열/객체로 변환할 수 없습니다 ({value!r}).") from exc
        return parsed

    raise ConvertError(f"{where}: 알 수 없는 타입 '{ctype}'.")


def _read_sheet(ws, table):
    """시트 -> row dict 리스트. 1행=헤더. (2행 타입 힌트는 선택적으로 건너뜀)"""
    sheet = table["sheet"]
    cols = table["columns"]
    col_names = [c[0] for c in cols]

    rows_iter = ws.iter_rows(values_only=True)
    try:
        header = next(rows_iter)
    except StopIteration:
        return []  # 빈 시트

    header = [("" if h is None else str(h).strip()) for h in header]
    # 헤더 -> 열 인덱스
    index = {}
    for name in col_names:
        if name not in header:
            raise ConvertError(f"[{sheet}] 헤더에 '{name}' 열이 없습니다. 헤더: {header}")
        index[name] = header.index(name)

    out = []
    for rownum, raw in enumerate(rows_iter, start=2):
        if raw is None:
            continue
        # 2행이 타입 힌트 행(int/float/str/bool/enum...)이면 건너뜀
        first_cell = raw[index[col_names[0]]] if index[col_names[0]] < len(raw) else None
        if rownum == 2 and isinstance(first_cell, str) and first_cell.strip().lower() in (
            "int", "float", "number", "bool", "str", "string", "enum"
        ):
            continue
        # 완전히 빈 행은 건너뜀
        if all(_is_blank(raw[i]) if i < len(raw) else True for i in index.values()):
            continue

        row = {}
        for (name, ctype, opts) in cols:
            i = index[name]
            cell = raw[i] if i < len(raw) else None
            row[name] = _coerce(cell, ctype, name, opts, sheet, rownum)
        out.append(row)
    return out


def _check_keys(rows, table):
    key = table.get("key")
    if not key:
        return
    seen = set()
    for r in rows:
        k = r.get(key)
        if k in seen:
            raise ConvertError(f"[{table['sheet']}] 중복된 키 {key}={k}")
        seen.add(k)


def _dump_json(rows):
    """Unity JsonUtility 호환 JSON 문자열. 한글 보존, 2칸 들여쓰기."""
    return json.dumps({"Rows": rows}, ensure_ascii=False, indent=2)


def convert_workbook(xlsx_path, out_dir, verbose=True):
    """워크북 전체 변환. 전부(all-or-nothing) 성공해야 파일을 쓴다.

    한 셀이라도 오류면 어떤 파일도 쓰지 않고 ConvertError 를 던진다.
    (일부만 갱신되어 데이터가 불일치하는 사고를 막기 위함)
    """
    wb = openpyxl.load_workbook(xlsx_path, data_only=True, read_only=True)
    present = set(wb.sheetnames)
    pending = []   # (sheet, dest, text, nrows) — 검증 통과분
    errors = []

    for table in schema.TABLES:
        sheet = table["sheet"]
        if sheet not in present:
            if not table.get("optional"):
                errors.append(f"[{sheet}] 워크북에 시트가 없습니다.")
            continue
        try:
            rows = _read_sheet(wb[sheet], table)
            _check_keys(rows, table)
            if not rows and not table.get("optional"):
                errors.append(f"[{sheet}] 데이터 행이 비어 있습니다.")
                continue
            dest = os.path.join(out_dir, table["json"] + ".json")
            pending.append((sheet, dest, _dump_json(rows), len(rows)))
        except ConvertError as e:
            errors.append(str(e))

    wb.close()

    if errors:
        raise ConvertError("변환 실패(파일을 쓰지 않았습니다):\n  - " + "\n  - ".join(errors))

    os.makedirs(out_dir, exist_ok=True)
    written = []
    for (sheet, dest, text, n) in pending:
        # UTF-8, BOM 없음, LF — Unity 가 그대로 읽음
        with io.open(dest, "w", encoding="utf-8", newline="\n") as f:
            f.write(text + "\n")
        written.append((sheet, dest, n))
        if verbose:
            print(f"  OK  {sheet:18s} -> {dest}  ({n} rows)")
    return written


def _watch(xlsx_path, out_dir, interval=1.0):
    print(f"[watch] {xlsx_path} 감시 중... (Ctrl+C 로 종료)")
    last = None
    while True:
        try:
            mtime = os.path.getmtime(xlsx_path)
        except OSError:
            time.sleep(interval)
            continue
        if mtime != last:
            last = mtime
            stamp = time.strftime("%H:%M:%S")
            print(f"[{stamp}] 변경 감지 -> 변환")
            try:
                convert_workbook(xlsx_path, out_dir)
                print(f"[{stamp}] 완료.")
            except ConvertError as e:
                print(f"[{stamp}] {e}", file=sys.stderr)
            except PermissionError:
                # Excel 이 저장 중이라 잠겨 있을 수 있음 — 잠깐 뒤 재시도
                last = None
        time.sleep(interval)


def main(argv=None):
    p = argparse.ArgumentParser(description="Excel(.xlsx) -> Unity JSON 변환기")
    p.add_argument("xlsx", help="입력 .xlsx 경로")
    p.add_argument("--out", default=None,
                   help="출력 폴더(기본: xlsx 옆 ./out). 저장소 적용 시 "
                        "Assets/Resources/Tables 로 지정")
    p.add_argument("--watch", action="store_true", help="파일 저장 시 자동 변환")
    args = p.parse_args(argv)

    xlsx_path = os.path.abspath(args.xlsx)
    if not os.path.isfile(xlsx_path):
        print(f"입력 파일을 찾을 수 없습니다: {xlsx_path}", file=sys.stderr)
        return 2
    out_dir = os.path.abspath(args.out) if args.out else os.path.join(
        os.path.dirname(xlsx_path), "out")

    if args.watch:
        try:
            _watch(xlsx_path, out_dir)
        except KeyboardInterrupt:
            print("\n[watch] 종료.")
        return 0

    print(f"변환: {xlsx_path}\n   -> {out_dir}")
    try:
        convert_workbook(xlsx_path, out_dir)
    except ConvertError as e:
        print(str(e), file=sys.stderr)
        return 1
    print("완료.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
