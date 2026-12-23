# Yummy 게임 데이터 Excel ↔ JSON 파이프라인

게임 수치/대화 데이터를 **Excel(.xlsx)** 로 편집하고, 저장하면 Unity 로더가 읽는
`Assets/Resources/Tables/*.json` 으로 **자동 변환**하는 파이프라인.

- 편집: `GameData.xlsx` (시트 = 테이블)
- 변환: `python` 스크립트 (openpyxl)
- 출력: 기존 JSON 스키마와 **왕복 검증 통과** (아래 참고)

---

## 1. 설계 비교 — 왜 "외부 Python" 방식인가

| 항목 | A. Unity 에디터 내 변환<br>(ClosedXML/EPPlus + Editor 스크립트) | **B. 외부 Python 스크립트 (채택)** |
|---|---|---|
| 저장소 영향 | DLL(ClosedXML/OpenXML SDK 등)을 `Assets/Plugins` 에 넣어야 함 → 바이너리가 저장소에 push됨 | **게임 JSON만 저장소에 남음.** xlsx·스크립트는 저장소 밖 |
| 메모리 규칙 적합성 | ✗ "Yummy 저장소엔 비게임 파일 금지" 와 충돌 | ✓ 규칙과 정확히 일치(기획/도구는 저장소 밖) |
| 라이선스 | EPPlus 5+ 는 비상업 한정(유료), ClosedXML 은 MIT지만 의존성 다수 | openpyxl(MIT), 추가 런타임 번들 불필요 |
| 자동 감지 | AssetPostprocessor 로 가능하나 xlsx가 Assets 안에 있어야 함(= 비게임 파일 유입) | `--watch` 로 저장 즉시 변환(폴링, 추가 의존성 없음) |
| 빌드 영향 | 에디터 전용이라 런타임엔 안 들어가지만 DLL 관리·충돌 위험 | 없음(빌드와 완전 분리) |
| 러닝코스트 | Unity 리임포트·컴파일 대기 | 가볍고 빠름, CLI/배치로 끝 |
| 단점 | 저장소 오염, 라이선스 | Python 설치 필요(이미 3.14 + openpyxl 확인됨) |

**결론: B 채택.** 이 프로젝트의 핵심 제약은 "저장소에 비게임 파일 금지 + 기획/도구는 저장소 밖"이다.
A는 이 규칙과 정면 충돌(DLL·xlsx가 저장소에 들어감)하므로, 저장소를 깨끗하게 유지하는 B가 맞다.
B는 `GameData.xlsx` 와 변환기를 저장소 밖(이 폴더/`design` 폴더)에 두고, **이미 게임 데이터인 JSON만**
`Assets/Resources/Tables/` 에 써 넣는다.

> 에디터 편의가 꼭 필요하면: `Assets/Editor` 에 python 을 호출하는 얇은 메뉴 스크립트를 둘 수 있으나,
> 그 자체가 저장소에 들어가는 도구 파일이므로 기본 설계에서는 제외했다(필요 시 선택).

---

## 2. 폴더 구성 (이 폴더 = 저장소 밖)

```
excelpipeline/
├─ GameData.xlsx        ← 저작용 마스터. 여기서 수치/대화를 편집
├─ schema.py            ← 테이블 스키마(단일 진실 공급원): 필드·타입·enum·시트 레이아웃
├─ excel_to_json.py     ← xlsx → json 변환기 (+ --watch 자동 변환)
├─ json_to_excel.py     ← json → xlsx (기존 JSON에서 템플릿 재생성)
├─ convert.bat          ← 더블클릭 1회 변환
├─ watch.bat            ← 더블클릭 자동 변환(저장 감시)
├─ ANALYSIS.md          ← 현재 테이블/로더 분석
└─ README.md            ← 이 문서
```

필요 패키지: **Python 3.x + openpyxl** (`pip install openpyxl`). 이 환경에선 Python 3.14 / openpyxl 3.1.5 확인됨.

---

## 3. 사용법

### 준비(한 번)
`convert.bat` / `watch.bat` 의 `OUT` 경로가 저장소의 Tables 폴더인지 확인:
```
set "OUT=C:\Lecture\Unity\Yummy\Assets\Resources\Tables"
```

### 편집 → 변환
1. `GameData.xlsx` 를 Excel로 연다. 각 시트가 테이블이다.
   - **1행 = 헤더(필드명, 수정 금지)**, **2행 = 타입 힌트(참고용)**, **3행부터 데이터**.
   - 틀 고정되어 있어 헤더/타입행은 항상 보인다.
2. 수치·대사를 수정하고 저장(Ctrl+S).
3. 변환:
   - 수동: **`convert.bat` 더블클릭** (또는
     `python excel_to_json.py GameData.xlsx --out "<Tables경로>"`)
   - 자동: **`watch.bat` 더블클릭** 후 켜두면 저장할 때마다 즉시 변환.
4. Unity 로 돌아오면 `Resources/Tables/*.json` 이 갱신되어 있다.
   (플레이 중 갱신 반영은 `TableManager.ReloadTable<T>()` 로 가능)

### 역변환(템플릿 재생성)
JSON을 손으로 고쳤거나 템플릿을 새로 뽑고 싶을 때:
```
python json_to_excel.py --src "C:\Lecture\Unity\Yummy\Assets\Resources\Tables" --out GameData.xlsx
```

---

## 4. 왕복(round-trip) 검증

`GameData.xlsx` 는 저장소의 기존 5개 JSON에서 `json_to_excel.py` 로 생성했고,
다시 `excel_to_json.py` 로 되돌려 **원본 JSON과 데이터가 완전히 동일**함을 확인했다.

```
RiceCakeTable      identical(data)=True
RiceCakeStepTable  identical(data)=True
RecipeTable        identical(data)=True
BalanceTable       identical(data)=True
SpeciesTable       identical(data)=True
```

표기 세부도 보존된다: `SteamTime: 5.0`(float 소수점 유지), `CountsForDining: true`(소문자 bool),
`BalanceTable.value: 2`(정수값은 정수 표기), 한글 원형 유지, 대사의 줄바꿈은 `\n` 으로 이스케이프.

### 안전장치
- **타입은 schema.py 가 강제** → Excel 셀 서식이 틀어져도 올바른 타입의 JSON 생성.
- enum(예 RequiredMachine, StepType, species)은 허용값만 통과, 아니면 에러.
- 키 중복 검사(ID/id/key). Unity 로더도 중복이면 실패하므로 사전 차단.
- **All-or-nothing**: 한 셀이라도 오류면 **어떤 파일도 쓰지 않는다**(일부만 갱신되는 사고 방지).
- 출력은 UTF-8(BOM 없음)/LF.

---

## 5. 대화(Dialogue) 테이블 — 신규 추가 설계

현재 코드에 대화 데이터가 없어 새 테이블로 추가한다. `GameData.xlsx` 에 **`DialogueTable` 시트**가 이미 포함되어 있고
샘플 3줄이 들어 있다(변환하면 `DialogueTable.json` 생성됨).

### 시트/JSON 스키마
| 필드 | 타입 | 설명 |
|---|---|---|
| id | string(키) | 고유 id. 예 `intro_01` |
| group | string | 대화 묶음. 예 `intro` (같은 group 을 order 순으로 재생) |
| order | int | group 내 줄 순서(1,2,3…) |
| speaker | string | 화자(종족/NPC 이름) |
| line | string | 대사. **셀 안에서 Alt+Enter 줄바꿈 가능** → JSON `\n` |
| emotion | string | 표정/연출 키(선택, 빈 값 허용) |
| next | string | 분기/다음 id(선택) |

JSON 형식(로더 호환):
```json
{ "Rows": [
  { "id":"intro_01","group":"intro","order":1,"speaker":"햄스터",
    "line":"드디어 우리 떡집 문을 여는구나!","emotion":"happy","next":"" }
] }
```

### 대응 C# 로더 (저장소에 추가할 것 — 예시)
`Assets/2.Scripts/Tables/DialogueTable.cs`:
```csharp
using System;
using System.Linq;
using System.Collections.Generic;

namespace RainbowBridge
{
    public sealed class DialogueTable : TableBase<DialogueTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public string id;
            public string group;
            public int order;
            public string speaker;
            public string line;
            public string emotion;
            public string next;
        }

        protected override string RelativePath => "DialogueTable";
        protected override string GetKey(Row row) => row.id;

        // group 의 대사를 order 순으로 반환
        public Row[] GetConversation(string group) =>
            Rows.Where(r => r.group == group).OrderBy(r => r.order).ToArray();
    }
}
```
(로더/스키마가 기존 테이블과 동일 패턴이라 `TableManager.EnsureTable<DialogueTable>()` 로 바로 쓸 수 있다.)

---

## 6. 저장소 적용 가이드 (메인 작업자용)

- **저장소에 넣는 것:** 변환 결과 JSON만. 경로 = `Assets/Resources/Tables/*.json`
  (기존 5개 + 신규 `DialogueTable.json`).
- **저장소에 넣지 않는 것(저장소 밖 유지):** `GameData.xlsx`, `*.py`, `*.bat`, 이 문서들.
  → 메모리 규칙 "Yummy 저장소엔 비게임 파일 금지 / 기획·도구는 저장소 밖" 준수.
- **신규 코드(선택):** 대화 기능을 쓸 때 위 `DialogueTable.cs` 를 `Assets/2.Scripts/Tables/` 에 추가.
  (DialogueTable.json 을 당장 쓰지 않을 거면 추가하지 않아도 기존 로더엔 영향 없음.)
- **필요 환경:** 데이터 담당 PC에 Python + openpyxl. 그 외 Unity 빌드/런타임엔 추가 의존성 없음.
- **워크플로 제안:** `GameData.xlsx` 와 이 도구 폴더를 저장소 밖 `design/` 류 폴더에 두고,
  담당자가 `watch.bat` 를 켠 채 Excel 편집 → 저장 시 자동으로 JSON 갱신 → Unity 에서 확인/커밋.
