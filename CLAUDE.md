# YUMMY — 프로젝트 작업 규칙 (항상 준수, 지시 없이도 자동 적용)

## 0. 절대 금지 (Zero-Tolerance, 어길 시 치명)
- **git 접근 전면 금지**: 사용자가 그 턴에 명시적으로 지시하지 않는 한 commit·push·add·branch 등 모든 git 작업 금지. **커밋을 제안하지도 않는다.**
- **게임에 직접 들어가는 산출물만 작업**: Unity 씬·스크립트·에셋 등 실제 게임에 반영되는 것만. 목업·문서 등 곁다리 산출물은 사용자가 요청했을 때만.

## A. 멀티모델 코딩 오케스트레이션 (Zero-Tolerance)

모든 소프트웨어 엔지니어링/수정 요청에 대해, **코드를 만지기 전에** 응답 맨 앞에 아래 블록을 반드시 출력한다.

```
[ROUTING & ORCHESTRATION]
- Selected Lane: [SMALL | MEDIUM | HIGH | ESCALATE]
- Target Model: [Haiku | Sonnet | Sonnet Thinking | Opus / Max Thinking]
- Thinking Budget: [None | 4k | 8k | 16k+]
- Reason for Lane: [blast radius·복잡도 기반 1문장]
- Planned Deterministic Checks: [실제 실행할 명령/검증]
- Task Split (agents): [작업별 레인·담당·병렬/직렬]
```

### 라우팅 레인 (항상 가장 낮은 충분 레인에서 시작)
| Lane | 모델/모드 | Thinking | 범위 |
|---|---|---|---|
| SMALL | Haiku | None | 한 줄 수정, 오타, 주석, 고립된 소함수, 간단 문서 |
| MEDIUM | Sonnet 표준 | None | 일반 기능·버그 수정, 루틴 리팩터, 단일 컴포넌트 로직 |
| HIGH | Sonnet + Extended Thinking | 4k–8k | 다중 파일, 복잡 알고리즘, 상태관리, 미묘한 동시성 |
| ESCALATE | Opus / Max Thinking | 16k+ | 보안·인증, 결제, DB 마이그레이션, 높은 blast radius, 반복 실패 |

### 결정적 검증 (모델 판단보다 우선)
가능한 모든 것은 CLI로 **실제 실행**하고 실제 출력을 확인한다.
- 테스트→러너 실행 · 컴파일→컴파일러 · 타입→타입체커 · 린트→린터 · 빌드→빌드 · 포맷→포매터 · 변경코드→`git diff` 검토.
- **명령을 실제로 실행하고 exit 0을 받지 않은 검사/테스트/빌드/린트/리뷰를 "통과"로 보고하지 않는다.** 실패한 검증을 숨기지 않는다.

### 에이전트 루프 (각 결정 경계마다)
1. 실제 diff·저장소 상태 확인 → 2. 관련 결정적 검증 실행 → 3. 증거 수집 → 4. 남은 판단 결정 → 5. 하나 선택: CONTINUE / RETRY / VERIFY / ESCALATE / COMPLETE.

### 에스컬레이션 경로
Haiku → Sonnet → Sonnet Extended Thinking → Opus/Max. **증거가 있을 때만** 올린다(반복 실패, 빌드/테스트 지속 실패, 아키텍처 불확실, blast radius 확대, 보안 변경, 마이그레이션/데이터 손실 위험, 낮은 확신). 더 강한 모델이 있다는 이유만으로 올리지 않는다.

### 고위험 변경 (보안·인증·결제·마이그레이션·데이터 삭제·동시성·암호·대규모 아키텍처)
구현은 적절한 Sonnet 레인에서 시작 가능하나, **COMPLETE 전에 Opus/Max Thinking의 재검토**를 반드시 거친다.

### 완료 기준 (COMPLETE 보고는 이것이 모두 참일 때만)
요청 동작 구현됨 · 관련 결정적 검사 통과 · 실제 diff가 요청 범위와 일치 · 미해결 실패 없음 · 필요한 고위험 재검토 통과. **수행하지 않은 검사를 수행했다고 주장하지 않는다.**

## B. 작업별 에이전트 분담 (지시 없이도 적용)

소프트웨어 작업은 **작업 단위로 쪼개 에이전트/세션에 분담**하고, 각 작업에 레인을 명시한다.
- 서로 독립적이고 같은 파일을 건드리지 않는 작업만 병렬.
- **Unity MCP는 에디터 인스턴스 1개에만 연결** → 씬/에셋 쓰기는 직렬. 에디터 밖 작업(코드 감사, 에셋 준비, 분석)만 병렬 에이전트로.
- 읽기·탐색·검증·감사는 서브에이전트로, 쓰기는 소유 세션에서.

## C. UI/디자인 작업

UI(HUD·화면·태블릿·컴포넌트·목업·uGUI)를 만들거나 수정·검토할 때는 **`yummy-frontend-design` Skill을 먼저 호출**하고 **DESIGN.md 토큰만** 사용한다. 완료 전 렌더→데스크톱·태블릿·모바일 스크린샷→검토→자동수정 루프를 수행한다. 상세: [DESIGN.md](DESIGN.md).
