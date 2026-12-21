# Yummy 팀 가이드 · 탐사, 전투, 요리 시험

레스토랑에서 플레이어가 누르는 버튼을 기준으로 코드를 따라가는 문서다. 아래 링크는 저장소 기준 상대 경로다. 수치와 단계는 현재 코드 및 JSON 기준이며 Unity 실행 검증은 하지 않았다.

## 1. 어디서 시작하는가

[RestaurantSceneController](../Assets/2.Scripts/Scenes/RestaurantSceneController.cs)가 버튼 클릭을 연결하고 `SceneCtrlManager.StartLoadScene`에 목적지를 넘긴다. 더보기는 메뉴를 펼치며, 실제 이동은 각 버튼을 눌렀을 때 발생한다.

```text
RestaurantScene
├─ 전투 버튼 → BattleScene
│             탐사 → 적과 충돌 → 턴제 전투 → 결과 확인 → 탐사
│             탐사 중 돌아가기 → RestaurantScene
└─ 레시피 버튼 → CookingScene
                목록 → 개방·승급 시험 → 채점 → 결과 확인 → 목록
                목록에서 돌아가기 → RestaurantScene
```

**탐사와 전투는 같은 씬을 쓴다.** 적과 접촉하면 탐사 오브젝트를 끄고 전투 오브젝트를 켠다. 결과 확인 후에는 기존 맵을 다시 켠다. 따라서 전투 복귀 문제는 씬 로더보다 `ExplorationManager.ReturnToMap`부터 확인한다.

## 2. 탐사와 적 추적

[TemporaryEncounterMap.Start](../Assets/2.Scripts/Temporary/TemporaryEncounterMap.cs)는 참조와 순찰 ID를 검사하고 카메라를 준비한다. 유닛을 생성하기 전에 `MapRoot` 하위의 물리 콜라이더로 NavMesh를 한 번 만든다. 이후 플레이어를 등록하고 순찰 지점별로 적을 생성한다.

| 대상 | 동작 | 담당 코드 |
|---|---|---|
| 플레이어 | WASD·방향키 입력을 받아 물리 프레임마다 이동 구간을 검사한다. 경계에 닿으면 벽을 따라 이동하도록 속도를 보정한다. | [TemporaryKeyboardInput](../Assets/2.Scripts/Temporary/TemporaryKeyboardInput.cs) → [TemporaryMover](../Assets/2.Scripts/Temporary/TemporaryMover.cs) |
| 적 | NavMeshAgent가 도달 가능한 경로를 따라 움직인다. 키네마틱 Rigidbody는 접촉을 전달한다. | [TemporaryRoamer](../Assets/2.Scripts/Temporary/TemporaryRoamer.cs) |
| 맵 이탈 | 탐사 화면에서 레스토랑으로 돌아간다. | [ExplorationReturnUI](../Assets/2.Scripts/Exploration/ExplorationReturnUI.cs) |

### 적 한 마리의 상태 변화

1. **Patrol** — 최초 생성 위치 주변에서 임의의 목적지를 고른다. 경로가 끝까지 연결되는 경우에만 이동한다. 순찰 대기 중에도 플레이어를 감지한다.
2. **Chase** — 적과 플레이어의 수평 거리가 감지 반경 이내면 추적 속도로 전환한다. 0.2초마다 플레이어 위치까지 경로를 다시 계산한다. 벽 너머도 거리 기준으로 감지하며 이동할 때는 장애물을 우회한다.
3. **Return** — 범위를 벗어나거나 경로를 찾지 못하면 순찰 속도로 최초 생성 위치에 돌아간다. 원점에서 0.2 이내에 도착하면 순찰과 감지를 재개한다. 복귀 중에도 직접 부딪히면 전투가 시작될 수 있다.

**설정 위치** — BattleScene → MapRoot → TemporaryEncounterMap. 기본값은 플레이어 속도 4, 순찰·복귀 속도 1.2, 추적 속도 3, 감지 반경 3이다. 각 Patrol의 Radius는 순찰 목적지를 뽑는 범위다. 추적 중 이동 거리를 제한하지 않는다.

**맵 제작 시 주의** — 현재 바닥은 MeshCollider다. 맵 생성 시 별도 NavMeshModifier가 없는 비트리거 BoxCollider를 통행 불가로 설정한다. 바닥을 박스 형태로 바꾸거나 런타임에 장애물을 추가한다면 `BuildNavigation`의 분류와 갱신 시점을 함께 검토한다.

## 3. 충돌부터 전투 복귀까지

| 순서 | 호출 지점 | 전달되는 정보와 처리 |
|---|---|---|
| 1 | `TemporaryRoamer.OnCollisionEnter` | 등록된 플레이어의 Rigidbody인지 확인한다. 감지 범위에 들어온 것만으로 전투가 시작되지는 않는다. |
| 2 | [InvestigationManager.Encounter](../Assets/2.Scripts/Exploration/InvestigationManager.cs) | 중복 접촉을 걸러낸 뒤 맵 ID, 조우 ID, 플레이어 위치·회전, 경비 직원 편성, 적 ID 배열을 [EncounterData](../Assets/2.Scripts/Exploration/EncounterData.cs)에 담는다. |
| 3 | [ExplorationManager.TryEncounter](../Assets/2.Scripts/Exploration/ExplorationManager.cs) | 진행 중이거나 이미 이긴 조우를 거른다. 맵을 정지하고 전투를 켠 뒤 `BattleManager.Begin`에 데이터와 결과 콜백을 전달한다. 시작에 실패하면 맵을 복구한다. |
| 4 | [BattleManager.Finish → Confirm](../Assets/2.Scripts/Battle/Core/BattleManager.cs) | 승패를 확정하고 결과를 표시한다. 확인을 누르면 [BattleResult](../Assets/2.Scripts/Exploration/BattleResult.cs)를 콜백으로 넘긴다. |
| 5 | `HandleResult → ReturnToMap → Resume` | 전투 상태를 정리하고 플레이어 위치·회전을 복구한다. 승리한 적만 숨긴다. 패배한 경우 같은 적과 1초간 재조우를 막는다. |

맵의 적 한 마리는 전투 한 건을 대표한다. 예를 들어 순찰 지점의 `ID`는 어느 조우를 제거할지 결정하고, `EnemyIDs`는 그 전투에 몇 마리의 어떤 적이 나올지 결정한다. 처치 기록은 현재 ExplorationManager의 맵 ID와 조우 ID 조합으로 관리한다.

## 4. 턴제 전투

### 편성과 스킬 연결

[GuardEmployeeManager.Spawn](../Assets/2.Scripts/Battle/Characters/GuardEmployeeManager.cs)은 고유한 EmployeeUID를 가진 경비 직원 3명과 프리팹·배치 지점을 검증한다. 전투 스탯을 찾을 때는 아래 연결을 사용한다.

```text
EncounterData.Guards → EmployeeData.CharacterID → EmployeeTable의 Stats·Attribute
                                               → Type → EmployeeSkillTable → SkillID → SkillTable
EncounterData.EnemyIDs → EnemyTable → 적 편성
```

종족을 추가할 때는 SpeciesTable과 함께 [EmployeeTable](../Assets/2.Scripts/Tables/EmployeeTable.cs)의 CharacterID, SpeciesId, Type, 전투 스탯을 확인한다. [GuardEmployee.Bind](../Assets/2.Scripts/Battle/Characters/GuardEmployee.cs)는 Type으로 스킬 목록을 조회한다.

### 아군 행동 한 번의 처리

1. [BattleUIManager](../Assets/2.Scripts/Battle/UI/BattleUIManager.cs)와 [BattleFieldInput](../Assets/2.Scripts/Battle/UI/BattleFieldInput.cs)이 선택을 전달한다. 단일 공격은 미리 선택한 생존 적이 있으면 그 적에게 실행한다. 전체 공격과 자기 버프는 개별 적 선택이 필요 없다.
2. `BattleManager.TryUseSkill`이 행동 가능 여부를 확인한다. 일반 공격은 스킬 인자에 null을 넘긴다. 방어는 `Defend`로 처리한다.
3. [BattleActionController.TryAct](../Assets/2.Scripts/Battle/Controllers/BattleActionController.cs)가 보유 스킬, 대상, SP를 검사한다. 실행이 확정되면 SP를 한 번 차감한다. 다단 공격은 대상이 쓰러지면 해당 대상의 나머지 타격을 멈춘다.
4. `Strike`에서 상성을 판정하고 [BattleCalculator](../Assets/2.Scripts/Battle/Controllers/BattleCalculator.cs)가 피해를 계산한다. 일반 공격은 직원 속성, 특별 공격은 스킬 속성을 쓴다. 발견 여부와 상관없이 실제 상성이 적용된다.
5. `EndAction`에서 추가 행동을 받으면 같은 직원이 다시 행동한다. 아니면 [BattleTurnController](../Assets/2.Scripts/Battle/Controllers/BattleTurnController.cs)가 행동 완료를 기록한다. 아군 행동이 끝나면 생존 적들이 무작위 생존 아군을 공격한다. 적 턴 종료 시 `Stats.EndRound`에서 버프 지속 시간을 줄인다.

**자동 전투** — `BattleManager.AutoTurn`은 행동 가능한 직원과 공격 대상을 정한다. `ChooseAttack`은 발견한 상성 정보와 예상 피해를 기준으로 일반 공격과 사용 가능한 공격 스킬을 비교한다. 선택 표시 후 수동과 같은 `TryUseSkill`을 호출한다.

### 약점 발견과 추가 행동의 차이

| 구분 | [BattleKnowledgeController](../Assets/2.Scripts/Battle/Controllers/BattleKnowledgeController.cs) | BattleActionController |
|---|---|---|
| 목적 | 플레이어에게 공개할 정보 결정 | 같은 아군이 다시 행동할지 결정 |
| 기준 | 전투 시작 시 적 종류별 약점 발견 20%. 유리한 공격은 약점, 불리한 공격은 저항, 비중립 피격은 적 고유 속성을 발견한다. 현재 공격·피격 발견율은 100%다. | 첫 약점 성공은 100%, 이후 연속 성공은 40%이며 상한은 90%다. 현재 확률이 매번 증가하지는 않는다. |
| 범위 | 같은 종류의 적끼리 이번 전투에서 공유한다. 중립과 중복 발견은 새 정보를 만들지 않는다. | 다단·광역도 행동당 한 번만 판정한다. 실패하거나 약점을 치지 않으면 연쇄가 끝난다. |

예를 들어 미발견 약점을 3연타로 공격해도 첫 타격부터 유리한 배율을 적용한다. 새 약점 정보는 한 번만 표시하고 추가 행동도 한 번만 판정한다.

## 5. 요리 개방과 승급

[CookingExamManager.Start](../Assets/2.Scripts/CookingExam/CookingExamManager.cs)는 외부 대기 요청과 에디터 시험 설정을 먼저 확인한다. 일반 진입에서는 [CookingUIManager 안의 RecipeExamMenu](../Assets/2.Scripts/CookingExam/CookingUIManager.cs)가 목록을 보여 준다.

1. **목록** — 단계 데이터에 등록된 레시피를 조회한다. 기본 팬케이크, 시험 통과 기록이 있는 레시피, 매장에서 ID 또는 표시 이름으로 획득한 레시피를 보유로 판정한다. 목록에 보여도 미보유면 시험을 시작할 수 없다.
2. **응시 조건** — 시험 기록이 0성이면 1성 개방 시험이다. 이후에는 다음 등급의 필요 경험치와 현재 경험치를 비교한다. 목표 단계가 없거나 최대 등급이면 시작할 수 없다.
3. **단계 구성** — `BeginFromMenu → BeginExam → Play`가 레시피와 목표 등급에 맞는 순서를 가져온다. [CookingStageView](../Assets/2.Scripts/CookingExam/CookingStageView.cs)는 도구와 완료 동작을, [CookingInputController](../Assets/2.Scripts/CookingExam/CookingInputController.cs)는 입력 전달을 담당한다. [CookingMiniGameBase.Create](../Assets/2.Scripts/CookingExam/CookingMiniGameBase.cs)가 계량·섞기·타이밍·배치·성형 판정을 선택한다.
4. **채점** — 단계가 끝나면 입력을 해제하고 점수와 가중치를 기록한다. 완료 연출 후 점수를 1초 보여 준다. 전체 가중평균이 레시피의 testScore 이상이면 합격이다.
5. **반영** — 목록에서 시작한 시험은 합격 즉시 `RecipeExamProgress.Apply`가 CookingManager의 개방 상태와 별점을 갱신하고 매장에 없는 레시피는 등록한다. 기존 매장 별점은 낮추지 않는다. 결과 확인은 화면을 정리하고 목록을 갱신한다.

| 목표 | 팬케이크 | 쿠키 |
|---|---|---|
| 1성 | 재료 넣기 → 반죽 섞기 → 반죽 붓기 → 팬케이크 굽기 | 오븐 굽기 |
| 2성 | 버터 올리기 추가 | 반죽 성형 추가 |
| 3성 | 시럽 뿌리기 추가 | 반죽 섞기 추가 |
| 4성 | 우유 계량 추가 | 재료 계량 추가 |
| 5성 | 초콜릿 올리기 추가 | 토핑 올리기와 플레이팅 추가 |

표는 이전 등급과의 차이다. 실제 실행 순서는 목표 등급별로 CookingStepTable에 전부 정의한다.

**저장 범위** — 시험 목록의 별점은 `RecipeExamProgress.Passed`에서 읽는다. 이 값은 씬 이동 중 유지되지만 실행 세션 초기화 때 지워진다. 매장 판매로 오른 등급과 시험 통과 등급은 다를 수 있다. 외부 `Queue/TryBegin` 요청과 에디터 단독 시험은 호출자가 결과 반영을 담당한다.

## 6. 변경할 때 먼저 볼 곳

런타임 JSON은 [Assets/8.Datas/Resources/Tables](../Assets/8.Datas/Resources/Tables)에 있다.

| 변경 목적 | 시작 지점 |
|---|---|
| 맵의 적 위치·숫자·전투 편성 | BattleScene → MapRoot → Patrols의 Spawn, ID, Radius, EnemyIDs |
| 적 추적 주기·복귀 조건 | TemporaryRoamer.Update |
| 직원 능력치·스킬 순서·소모 SP | EmployeeTable → EmployeeSkillTable의 SlotIndex → SkillTable |
| 적 스탯·상성 배율·약점 발견 및 연쇄 확률 | EnemyTable, AttributeTable, BattleConfigTable |
| 레시피 합격선·최대 등급 | RecipeTable의 testScore, maxStar |
| 목표 등급별 순서·가중치·허용 범위 | CookingStepTable의 targetStar, stepOrder, weight, rangeScale과 CookingMiniGameTable의 연결 행 |
| 기본 레시피·완료 연출 시간·점수 표시 시간 | CookingConfigTable의 starterRecipeId, transitionSeconds, resultHoldSeconds |

### 문제가 생겼을 때 확인 순서

- **적이 따라오지만 전투가 시작되지 않음** — 플레이어 Rigidbody 등록 → 충돌 콜라이더 → 재조우 제한 → 경비 3명의 UID와 CharacterID → 전투 배치 지점 순으로 확인한다.
- **전투가 끝났는데 맵이 보이지 않음** — 결과 확인 버튼 → BattleManager.Confirm → ExplorationManager.HandleResult → InvestigationManager.Resume 순으로 확인한다.
- **합격했는데 레시피가 보이지 않음** — 목록에서 시작한 시험인지 → Result.RecipeID → RecipeExamProgress.Star → CookingManager 진행 정보 → RestaurantManager 보유 목록 순으로 확인한다.
