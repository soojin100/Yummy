# -*- coding: utf-8 -*-
"""
Yummy 게임 데이터 테이블 스키마 정의 (단일 진실 공급원 / single source of truth).

- Unity 로더(JsonTableLoader + JsonUtility.FromJson<TableFile<T>>)가 요구하는
  JSON 형식은 항상  { "Rows": [ { ...row... }, ... ] }  이다.
- 각 Row 의 필드 이름/순서/타입은 Assets/2.Scripts/Tables/*.cs 의 [Serializable] 클래스와
  정확히 일치해야 한다 (JsonUtility 는 대소문자 구분, 타입 엄격).
- 이 파일이 Excel 시트 ↔ JSON 변환의 기준이다. 타입은 여기서 강제하므로
  Excel 에서 셀 서식이 틀어져도 올바른 JSON 이 생성된다.

타입(type) 값:
  "int"    : 정수.                  JSON 에 정수로 출력 (예: 30)
  "float"  : 실수(항상 소수점 유지). JSON 에 소수로 출력 (예: 5.0)
  "number" : 실수 필드지만 정수값이면 정수로 출력(원본 표기 보존용, BalanceTable.value)
  "bool"   : 참/거짓.               JSON 에 true/false
  "str"    : 문자열.
  "enum"   : 문자열이되 allowed 목록만 허용(검증용). C# enum 과 매칭.
"""

# 각 테이블: 시트 이름, 출력 JSON 파일명(확장자 제외: Resources/Tables/<json>.json),
#           키 컬럼(중복 검사용), 컬럼 목록 [(이름, 타입, {옵션})]
TABLES = [
    {
        "sheet": "RiceCakeTable",
        "json": "RiceCakeTable",
        "key": "ID",
        "csharp": "RiceCakeTable.Row (Assets/2.Scripts/Tables/RiceCakeTable.cs)",
        "columns": [
            ("ID",              "int",   {}),
            ("Name",            "str",   {}),
            ("DisplayOrder",    "int",   {}),
            ("BasePrice",       "int",   {}),
            ("GradeBonus",      "int",   {}),
            ("ProductionCount", "int",   {}),
            ("PiecesPerBox",    "int",   {}),
            ("SteamTime",       "float", {}),
            ("ColorHex",        "str",   {}),
            ("RequiredMachine", "enum",  {"allowed": ["None", "Mill", "Juicer"]}),
            ("CountsForDining", "bool",  {}),
            # Resources 상대경로 아이콘(예: "MenuArt/1001"). 비면 "" (코드 기본값 사용).
            ("Icon",            "str",   {"default": ""}),
        ],
    },
    {
        "sheet": "RiceCakeStepTable",
        "json": "RiceCakeStepTable",
        "key": "ID",
        "csharp": "RiceCakeStepTable.Row (Assets/2.Scripts/Tables/RiceCakeStepTable.cs)",
        "columns": [
            ("ID",         "int", {}),
            ("RiceCakeID", "int", {}),
            ("StepOrder",  "int", {}),
            # SeolgiCooking.Step enum 과 일치해야 함
            ("StepType",   "enum", {"allowed": [
                "GrindMugwort", "RemoveStems", "BlendStrawberries",
                "MixFlour", "FillSteamer", "StackSugar", "Slice",
            ]}),
        ],
    },
    {
        "sheet": "FurnitureTable",
        "json": "FurnitureTable",
        "key": "ID",
        "csharp": "FurnitureTable.Row (Assets/2.Scripts/RunningStore/FurnitureTable.cs)",
        "columns": [
            ("ID",          "int",  {}),
            ("Name",        "str",  {}),
            ("Price",       "int",  {}),
            ("Prefab",      "str",  {}),
            ("Icon",        "str",  {"default": ""}),
            ("Description", "str",  {"default": ""}),
        ],
    },
    {
        "sheet": "RiceCakeBomTable",
        "json": "RiceCakeBomTable",
        "key": "ID",
        "csharp": "RiceCakeBomTable.Row (Assets/2.Scripts/Tables/RiceCakeBomTable.cs)",
        "columns": [
            ("ID",     "int",  {}),
            ("Name",   "str",  {}),
            ("BaseID", "int",  {}),
            ("Items",  "json", {"default": "[]"}),
        ],
    },
    {
        "sheet": "RecipeTable",
        "json": "RecipeTable",
        "key": "id",
        "csharp": "RecipeTableRow (Assets/2.Scripts/Tables/RecipeTable.cs)",
        "columns": [
            ("id",          "str", {}),
            ("displayName", "str", {}),
            ("sellPrice",   "int", {}),
            ("testScore",   "int", {}),
            ("maxStar",     "int", {}),
            ("expPerSale",  "int", {}),
            ("star1Exp",    "int", {}),
            ("star2Exp",    "int", {}),
            ("star3Exp",    "int", {}),
            ("star4Exp",    "int", {}),
            ("star5Exp",    "int", {}),
        ],
    },
    {
        "sheet": "BalanceTable",
        "json": "BalanceTable",
        "key": "key",
        "csharp": "GameBalanceTable.Row (Assets/2.Scripts/Tables/GameBalanceTable.cs)",
        "columns": [
            ("key",   "str",    {}),
            # C# 필드는 float 이지만 원본이 정수 표기이므로 정수값은 정수로 출력
            ("value", "number", {}),
        ],
    },
    {
        "sheet": "SpeciesTable",
        "json": "SpeciesTable",
        "key": "id",
        "csharp": "현재 로더 클래스 없음 — JSON 스키마만 존재 (Assets/Resources/Tables/SpeciesTable.json)",
        "columns": [
            ("id",              "str",  {}),
            ("species",         "enum", {"allowed": [
                "Hamster", "Cat", "Dog", "Ferret", "Otter", "RedPanda", "SugarGlider",
                "Rabbit", "Frog", "Kiwi", "BabyPig", "Monkey", "BetaFish",
            ]}),
            ("displayName",     "str",  {}),
            ("evolution",       "enum", {"allowed": [
                "None", "AustralianRabbit", "Ostrich", "Boar", "Chimpanzee", "Gorilla",
            ]}),
            ("evolutionLevel",  "int",  {}),
            ("evolution2",      "enum", {"allowed": [
                "None", "AustralianRabbit", "Ostrich", "Boar", "Chimpanzee", "Gorilla",
            ]}),
            ("evolution2Level", "int",  {}),
        ],
    },
    # ───────────────────────────────────────────────────────────────────────
    # 신규 제안: 대화(Dialogue) 테이블.
    #   현재 코드베이스에 대화 데이터가 전혀 없어 새로 추가하는 설계이다.
    #   group 으로 한 대화를 묶고 order 로 줄 순서를 정한다. 멀티라인 텍스트 가능.
    #   대응 C# 로더 예시는 README.md 참고.
    # ───────────────────────────────────────────────────────────────────────
    {
        "sheet": "RiceIngredientTable",
        "json": "RiceIngredientTable",
        "key": "ID",
        "csharp": "RiceIngredientTable.Row (Assets/2.Scripts/Tables/RiceIngredientTable.cs)",
        # 워크북에 아직 시트가 없음(기존 Resources/Tables/RiceIngredientTable.json은
        # 별도 경로로 유지 중). optional로 두어 시트 없을 때도 변환이 깨지지 않게 하고
        # 기존 JSON을 보존한다. 시트를 추가하면 그때부터 이 스키마로 검증된다.
        "optional": True,
        "columns": [
            ("ID",         "int",   {}),
            ("Name",       "str",   {}),
            ("PrefabName", "str",   {}),
            ("PricePerKg", "int",   {}),
            # 0 ambient, 1 refrigerated, 2 frozen
            ("Storage",    "int",   {}),
            ("PackGrams",  "int",   {"default": 100}),
            ("SpoilSeconds", "float", {}),
            # Resources 상대경로 아이콘(예: "MenuArt/ing_1"). 비면 "" (코드 기본값 사용).
            ("Icon",       "str",   {"default": ""}),
        ],
    },
    # ───────────────────────────────────────────────────────────────────────
    # 신규 제안: UI 텍스트(UIText) 테이블.
    #   PriceTablet/BoxBarUI 등의 하드코딩 한글 UI 문자열을 key→text로 테이블화.
    #   대응 C# 로더: Assets/2.Scripts/Tables/UITextTable.cs
    # ───────────────────────────────────────────────────────────────────────
    {
        "sheet": "UITextTable",
        "json": "UITextTable",
        "key": "key",
        "csharp": "UITextTable.Row (Assets/2.Scripts/Tables/UITextTable.cs)",
        "columns": [
            ("key",  "str", {}),
            ("text", "str", {}),
        ],
    },
    {
        "sheet": "DialogueTable",
        "json": "DialogueTable",
        "key": "id",
        "csharp": "신규 제안 — DialogueTable.Row (예시는 README.md 참고)",
        "optional": True,  # 워크북에 시트가 없으면 조용히 건너뜀
        "columns": [
            ("id",      "str", {}),              # 고유 키 (예: intro_01)
            ("group",   "str", {}),              # 대화 묶음 id (예: intro)
            ("order",   "int", {}),              # group 내 줄 순서 (1,2,3...)
            ("speaker", "str", {}),              # 화자 (종족/NPC 이름)
            ("line",    "str", {}),              # 대사 (줄바꿈 가능)
            ("emotion", "str", {"default": ""}), # 표정/연출 키 (선택)
            ("next",    "str", {"default": ""}), # 분기/다음 id (선택)
        ],
    },
]


def get_table(sheet_name):
    for t in TABLES:
        if t["sheet"] == sheet_name:
            return t
    return None
