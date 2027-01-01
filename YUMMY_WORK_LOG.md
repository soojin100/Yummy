# YUMMY 작업 기준 및 진행 기록

## 현재 기준

- 기준 커밋: `main` / `c1d5715` (`아직 작업중 (작업금지!!)`).
- 현재 작업 트리의 tracked 파일은 위 `main` 기준으로 복원했다.
- 이전 미커밋 작업은 삭제하지 않고 `stash@{0}` (`codex-pre-main-restart-2027-01-01`)에 보존했다.
- Git commit/push는 하지 않는다. 이후 변경은 작업 트리에서 검증한 뒤 사용자가 결정한다.

## 사용자 요구사항 요약

- 발견된 버그·예외상황·요리 과정의 물리/상태 버그를 모두 진단하고 수정한다.
- UI/UX 통일성을 유지하고, 배경 이미지·패널 밖으로 텍스트나 아이콘이 삐져나오지 않게 한다.
- 설명창의 누락·불친절한 문구를 점검하고, 카메라 시점·위치 저장·씬 하이어라키를 확인한다.
- Unity 실행 검증은 허용한다. 빌드는 사용자가 별도로 요청하기 전에는 실행하지 않는다.
- 작업 중 새 메시지가 와도 명시적인 중단 요청이 아니면 진행 중인 작업을 중단하지 않는다.
- 역할별 기존 에이전트를 재사용하고, UI/씬·프로그래밍·QA·물리·파일 정리 작업을 분리한다.
- 결과를 작업 종료 즉시 보고하고, 완료되지 않은 상태를 완료라고 말하지 않는다.
- UI 작업은 `ui-ux-pro-max`/게임 UI 규칙과 프로젝트의 `DESIGN.md` 토큰을 따른다.
- 매 작업 전 실제 저장소 상태와 diff를 확인하고, 결정 가능한 검증은 Unity/CLI로 실행한다.

## 지금까지 확인된 주요 문제와 작업

1. `SceneCtrlManager.cs`
   - iterator의 잘못된 `return`과 `UnityEngine.Object` 모호성 문제를 조사했다.
   - TMP API 호환성 오류(`textOverflowMode`)도 확인했다.

2. 요리/물리/상점 흐름
   - 조리 스테이션 focus가 이동형 가구에 종속되던 문제를 수정했다.
   - 재료 상자·BoxStand 초기화, IngredientCabinet shelf 복구, 배송/선반 landing 검증을 보강했다.
   - 주문·요리·배송·폐기·직원 흐름을 `SimulatorCheck`로 검증했다.

3. UI
   - `BoxBarUI`의 TMP/legacy Text 바인딩, 포커스 containment, 주문 카드 HUD, safe-area 관련 변경을 작업했다.
   - `StoreUI/Yummy Dishes`가 주문 카드 영역이며, 주문 데이터는 `TakeoutCounter.OrderedRows()`에서 공급됨을 확인했다.
   - 이전 작업에서 `Tablet.prefab`을 삭제했다가 태블릿 운영 UI가 사라지는 회귀가 발생했다.
   - 이 회귀를 보존한 뒤 `main` 기준으로 복원했으므로, 이후에는 main의 최신 UI를 기준으로 다시 검토한다.

4. 검증기
   - 이전 작업에서는 `SimulatorCheck`가 삭제된 태블릿의 `Ingredient0~11 Button`을 검사하는 문제를 발견했다.
   - 현재 main 기준으로 복원했으므로, 최신 UI 계약에 맞는 검증을 다시 설계하기 전에 main의 실제 UI 구조를 먼저 확인한다.

## 다음 작업 절차

1. `main`의 RiceShopScene/RiceShopCanvas/StoreUI/Tablet 구조와 현재 씬 인스턴스를 읽기 전용으로 대조한다.
2. 사용자가 말한 “main에 작업한 최신 UI”의 실제 프리팹·씬·GUID를 확정한다.
3. UI/주문/요리/물리/설명창 문제를 각각 분리해 수정한다.
4. Unity Play Mode에서 주문 수신→주문 카드 표시→요리→진열/서빙까지 확인한다.
5. 각 단계의 diff와 검증 결과를 이 기록에 추가하고, 미해결 항목이 있으면 완료 보고하지 않는다.

## 2027-01-01 재점검 진행

### Active Task

- Owner: Carson (QA/조리 흐름), Parfit (UI/UX), Codex (통합·결과 보고)
- Next Action: 최종 diff와 UI/QA 검증 결과를 사용자에게 보고한다.
- Last Evidence: `SIM PASS`, cold delivery `shipment=875 / expected=875`, staff `rice:1001 / count=24 / grade=A`, 최신 예외 0, `git diff --check` 통과.
- Blocker: 빌드는 사용자 지시에 따라 실행하지 않았으며, Unity Editor 재실행 시각 검증은 별도 확인이 필요하다.

### Continuation Guard

- 사용자 메시지는 작업 취소가 아니라 현재 QA/UI 작업에 추가된 입력으로 처리한다.
- `final` 응답은 모든 에이전트 terminal 상태·Next Action 완료·검증 통과·blocker 없음이 확인될 때까지 금지한다.
- 현재 Next Action은 최종 diff 및 검증 결과 보고다. `SIM PASS`와 UI 입력 설정 검증은 확보했다.
- 작업 중단 조건을 명확히 고정했다: 요청·검증·blocker가 하나라도 남아 있으면 `CONTINUE`; `COMPLETE`일 때만 작업 루프를 중단할 수 있다.

- `ui-ux-pro-max`, `game-ui-ux`, `systematic-debugging` 규칙을 읽고 적용했다. UI 검색 스크립트는 이 환경에서 Python 실행이 차단되어 내장 규칙을 fallback으로 사용했다.
- 기존 UI 에이전트가 main의 `Tablet.prefab`/`StoreUI.prefab`를 유지한 상태로 `SceneCtrlManager.cs`, `BoxBarUI.cs`, `SafeAreaFitter.cs`를 수정했다. SafeArea는 StoreUI 콘텐츠에만 적용하고 전체 배경 Canvas는 건드리지 않는다.
- 기존 QA 에이전트가 `SeolgiCooking.cs`, `IngredientCabinet.Picking.cs`, `SimulatorCheck.cs`, `GridPlayCheck.cs`와 조리/상점 상태 방어 코드를 수정했다.
- Unity 화면의 하단 콘솔에서 `IngredientCabinet.Picking.cs`의 `!item` 컴파일 오류를 실제로 발견했고, `item == null`로 수정했다.
- `TMP_Text.enableWordWrapping`은 obsolete 경고를 재발시키지 않도록 `textWrappingMode = TextWrappingModes.Normal`로 교체했다.
- Unity Play Mode에서 주문→조리→완료→진열/판매 시나리오를 실행했고 `SIM PASS`를 확보했다. UI는 Tablet/StoreUI 유지, containment, 입력 포커스, EventSystem navigation 변경을 diff와 런타임 화면으로 확인했다.
- 주문 카드가 긴 레시피에서 숨겨지지 않도록 `BoxBarUI.Build.cs`의 카드 viewport에 Clamped 가로 스크롤과 실제 content 폭을 추가했다. RectMask2D로 viewport 밖 렌더링은 계속 차단한다.

### 2027-01-01 UI 전수 화면 검증 재개

- Active Task: Tablet/StoreUI/Yummy Dishes/조리 단계 HUD/설명창/포커스/비율·SafeArea 검증
- Owner: Codex
- Next Action: Unity Editor 인스턴스가 연결되면 RiceShopScene을 데스크톱·태블릿·모바일 비율로 Play Mode 확인하고 화면 증거를 수집한다.
- Last Evidence: 정적 검사에서 RiceShopCanvas CanvasScaler 기준 해상도 1280x720, StoreUI·KitchenUI World Space Canvas, Yummy Dishes와 main Tablet GUID 참조를 확인했다. `m_sendNavigationEvents: 1` 및 InputSystemUIInputModule 참조도 확인했다.
- Blocker: Unity MCP `instance_count: 0`; 현재 실제 Unity 화면/스크린샷을 확보할 수 없다. 빌드는 실행하지 않는다.
- 정적 후속 수정: Tablet 루트의 `1000x620` 고정 크기가 좁은 화면에서 이탈할 수 있어 `BoxBarUI.FitTabletToAvailableArea()`로 부모 RectTransform의 가용 영역에 맞춰 균등 축소하도록 보강했다. main Tablet/StoreUI 자산은 삭제·교체하지 않았다.
- Tablet authored 대조: Home의 관리 카드 텍스트 키는 `Tab1/Tab0/Tab4/Tab3`이고 코드가 기대하던 `PadMarket/PadPrices/PadStaff/PadExpansion`은 존재하지 않아 `PriceTablet.appKeys`를 authored 키로 교정했다. authored Button은 EventTrigger를 동적으로 추가하지 않고 `Button.onClick`을 재사용하도록 바꿨다. 주문 카드는 `Yummy Dishes` 아래 데이터 기반으로 생성되는 유일한 동적 콘텐츠이며 authored Tablet/page hierarchy를 교체하지 않는다.
- RiceShopScene 인스턴스 대조: `RiceShopCanvas` source GUID `9dba...`가 올바르고 `StoreUI`/`KitchenUI`를 중첩 참조하며, scene override에 `m_RemovedGameObjects=[]`, `m_AddedGameObjects=[]`, `m_AddedComponents=[]`를 확인했다. 단, Canvas root override의 `m_LocalScale.x/y/z`가 모두 0이어서 1로 복구했다.
