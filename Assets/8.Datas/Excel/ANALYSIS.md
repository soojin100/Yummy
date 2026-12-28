# ANALYSIS — 현재 데이터 테이블 / 로더 분석

> 대상: `C:\Lecture\Unity\Yummy`
> 데이터 클래스: `Assets/2.Scripts/Tables/`  ·  JSON: `Assets/Resources/Tables/`

## 1. 로더 동작 (가장 중요)

데이터는 **Unity 내장 `JsonUtility`** 로 로드된다. 파이프라인이 만드는 JSON은 이 규칙을 반드시 지켜야 한다.

- `JsonTableLoader.TryLoad<T>()`
  - `Resources.Load<TextAsset>("Tables/" + RelativePath)` 로 읽는다.
    → JSON 파일은 **`Assets/Resources/Tables/<RelativePath>.json`** 에 있어야 하고,
      확장자 없이 `Tables/<이름>` 으로 접근된다.
  - `JsonUtility.FromJson<TableFile<T>>(asset.text)` 로 역직렬화.
    `TableFile<T>` 는 `public T[] Rows;` 단 하나의 필드를 가진다.
  - **따라서 모든 테이블 JSON의 최상위 형식은 고정이다:**
    ```json
    { "Rows": [ { ...row... }, { ...row... } ] }
    ```
  - `Rows` 가 없거나 비어 있으면 로드 실패(에러 로그).
- `TableBase<TRow>.Load()` 는 `Rows` 를 읽어 `GetKey(row)` 를 키로 Dictionary 를 만든다.
  키가 비었거나 **중복이면 로드 실패**.
- `TableManager` 가 테이블들을 등록/보관(`GetTable<T>()`, `ReloadTable<T>()`).

### `JsonUtility` 의 제약 (파이프라인이 맞춰야 하는 점)
- 필드 이름은 **대소문자까지 정확히** 일치해야 함. 모르는 키는 무시, 빠진 키는 기본값(0/false/"").
- 타입 엄격: `int` 필드에 `5.0`/`"5"` 를 넣으면 깨질 수 있음 → 정수는 정수로, 실수는 숫자로 출력.
- `bool` 은 `true`/`false`(소문자). `[NonSerialized]` 필드는 JSON에 넣지 않음(런타임 계산용).
- 중첩 배열/딕셔너리 미지원 — 여기 테이블들은 모두 **평면(flat) 행** 이라 문제 없음.
- UTF-8(BOM 없음)로 저장하면 한글 정상 로드.

## 2. 테이블별 스키마

### RiceCakeTable  (`RiceCakeTable.json` → `RiceCakeTable.Row`)
떡(설기) 메뉴 정의. 키 = `ID`. 런타임에 `ColorHex`→Tint, `RequiredMachine`→enum, Step 배열이 계산됨.

| 필드 | 타입 | 비고 |
|---|---|---|
| ID | int | 키. 예 1001 |
| Name | string | 한글 가능 |
| DisplayOrder | int | 메뉴 정렬 |
| BasePrice | int | ≥0 |
| GradeBonus | int | ≥0, 등급당 가격 보너스 |
| ProductionCount | int | >0, 한 판 생산량. PiecesPerBox 로 나누어떨어져야 함 |
| PiecesPerBox | int | >0 |
| SteamTime | **float** | ≥0 (예 `5.0`) |
| ColorHex | string | `#RRGGBB` 형식 |
| RequiredMachine | enum | `None` / `Mill` / `Juicer` |
| CountsForDining | bool | 매장식사 집계 여부 |

검증 규칙(로더): ProductionCount % PiecesPerBox == 0, ColorHex 파싱 가능,
RequiredMachine 유효, 딸기 손질/분쇄 단계는 Juicer 필요, 쑥 분쇄는 Mill 필요, 메뉴 중 `None` 1개 이상 필요.

### RiceCakeStepTable  (`RiceCakeStepTable.json` → `RiceCakeStepTable.Row`)
떡별 조리 단계. 키 = `ID`. `RiceCakeID` 로 묶고 `StepOrder` 순으로 정렬.

| 필드 | 타입 | 비고 |
|---|---|---|
| ID | int | 키. 예 100101 |
| RiceCakeID | int | RiceCakeTable.ID 참조 |
| StepOrder | int | 그룹 내 1,2,3... 오름차순(중복/역순 불가) |
| StepType | enum | `SeolgiCooking.Step`: GrindMugwort, RemoveStems, BlendStrawberries, MixFlour, FillSteamer, StackSugar, Slice |

규칙(로더): 각 떡은 2단계 이상이고 **마지막 단계는 반드시 `Slice` 하나**.

### RecipeTable  (`RecipeTable.json` → `RecipeTableRow`)
레시피/별(star) 성장. 키 = `id` (문자열).

| 필드 | 타입 | | 필드 | 타입 |
|---|---|---|---|---|
| id | string(키) | | star1Exp | int |
| displayName | string | | star2Exp | int |
| sellPrice | int | | star3Exp | int |
| testScore | int | | star4Exp | int |
| maxStar | int | | star5Exp | int |
| expPerSale | int | | | |

### BalanceTable  (`BalanceTable.json` → `GameBalanceTable.Row`)
키-값 밸런스 상수. 키 = `key` (문자열). `GetInt/GetFloat` 로 조회.

| 필드 | 타입 | 비고 |
|---|---|---|
| key | string | 점 표기 네임스페이스. 예 `restaurant.maxWaves` |
| value | float | C# 필드는 float. 정수 표기(예 `2`)·실수 표기 모두 허용 |

### SpeciesTable  (`SpeciesTable.json`)
동물 종족/진화. 키 = `id`. **주의: 아직 이 JSON을 읽는 C# 로더 클래스가 없음**
(현재 `SpeciesData` 는 별개의 ScriptableObject). JSON 스키마만 존재하므로 아래 형태 그대로 유지한다.

| 필드 | 타입 | 비고 |
|---|---|---|
| id | string(키) | 예 `monkey` |
| species | enum | `DefineHelper.Species` 값 |
| displayName | string | 한글 |
| evolution | enum | `EvolvedSpecies`: None/AustralianRabbit/Ostrich/Boar/Chimpanzee/Gorilla |
| evolutionLevel | int | |
| evolution2 | enum | (원숭이 2차 진화 등) |
| evolution2Level | int | |

### (ScriptableObject — 이 파이프라인 범위 밖)
`RecipeData`, `MachineData`, `SpeciesData` 는 JSON이 아니라 `[CreateAssetMenu]` 에셋(.asset)으로 관리된다.
Excel/JSON 파이프라인 대상이 아니므로 변환하지 않는다. (필요 시 별도 작업)

## 3. 대화(Dialogue) 데이터
현재 코드베이스 전체에 대화 테이블/데이터가 **전혀 없다**(`dialogue` 검색 결과 0건).
→ 신규 테이블로 설계해 추가한다. 상세 스키마와 C# 로더 예시는 `README.md` 의 "대화 테이블" 절 참고.
