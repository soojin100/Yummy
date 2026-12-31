# YUMMY — 디자인 시스템 (DESIGN.md)

> 단일 진실 소스(Single Source of Truth). UI를 만들거나 수정할 때는 이 문서의 **디자인 토큰**만 쓴다.
> 임의의 hex/px 금지 — 값이 없으면 여기 먼저 추가하고 쓴다.

제품: **YUMMY** — PC 1인칭 3D 떡집 운영 게임 (Unity 6000.x, URP, uGUI+TMP).
타깃: 캐주얼·코지 시뮬 플레이어. 화면: 가로 16:9. 입력: 마우스/키보드.
확정 아트 디렉션: **한국 전통 × 코지** (한지 질감 · 먹 남청 선 · 단청 포인트색 · 코지 라운드).

---

## 0. 어떤 디자인 체계를 선택했나 (근거)

4개 공식 가이드라인은 모두 **생산성·엔터프라이즈 앱**을 위한 것이라, 컴포넌트 외형을 그대로 가져오면
코지 게임 HUD엔 맞지 않는다(정보 밀도 과다, 차가운 중립색). 그래서 **외형은 YUMMY 아트 디렉션**으로 두고,
각 체계에서 **검증된 기반 원칙만** 골라 토큰 체계로 통일한다.

| 출처 | 가져온 것 | 참고 |
|---|---|---|
| Microsoft **Fluent 2** | **4px 기준 그리드**(모든 간격·크기를 4의 배수) | https://fluent2.microsoft.design/layout |
| IBM **Carbon** | **토큰 3계층**: 원시(primitive) → 의미(semantic) → 컴포넌트 | https://carbondesignsystem.com/building-blocks/foundations/spacing/overview |
| Apple **HIG** | **시각적 위계·여백·명료성**, 최소 44pt 터치 타깃 | https://developer.apple.com/design/human-interface-guidelines/layout |
| Google **Material 3** | **적응형 레이아웃·색 역할 시스템·브레이크포인트** | https://m3.material.io/foundations/layout/canonical-layouts |

**명시적 비채택:** Carbon/Fluent의 데이터 밀집 컴포넌트 외형, 중립 그레이 팔레트, 엔터프라이즈 레이아웃은
게임 HUD의 "정보 최소·몰입" 원칙에 반하므로 쓰지 않는다. (요구사항: 평판·매출·매장·대기 미표시, 정보 최소)

---

## 1. 디자인 토큰

### 1.1 색 — 원시(Primitive)
```
--c-hanji-50:  #FBF4E3   /* 밝은 한지 (패널) */
--c-hanji-100: #EFE5CE   /* 한지 바탕 */
--c-hanji-200: #E6D9BC   /* 한지 음영 */
--c-ink:       #2E4654   /* 먹 남청 */
--c-ink-2:     #4B5E68
--c-juhong:    #C65B3C   /* 단청 주홍 (주 포인트) */
--c-juhong-hi: #D7714E
--c-juhong-lo: #A5472C
--c-chija:     #C79A3C   /* 단청 치자 (금화) */
--c-chija-hi:  #E0BE6A
--c-cheongrok: #3E7A6E   /* 단청 청록 (보조) */
--c-alert:     #B23A2E
--c-success:   #5E8C6E
--c-sub:       #857B68   /* 약한 텍스트 */
--c-faint:     #B4A88F
```

### 1.2 색 — 의미(Semantic) · 이것을 컴포넌트에서 쓴다
```
--bg:            var(--c-hanji-100)
--surface:       var(--c-hanji-50)
--surface-glass: rgba(251,244,227,.52)      /* + backdrop-blur 16px: 반투명 한지 글래스 */
--text:          var(--c-ink)
--text-weak:     var(--c-sub)
--text-invert:   #FFFFFF
--border:        rgba(46,70,84,.22)          /* 먹 남청 헤어라인 */
--accent:        var(--c-juhong)             /* 주 액션·활성 */
--accent-press:  var(--c-juhong-lo)
--on-accent:     #FFFFFF
--highlight:     var(--c-chija)              /* 재화·강조 */
--secondary:     var(--c-cheongrok)
--danger:        var(--c-alert)              /* 품절·경고 */
--ok:            var(--c-success)
--focus-ring:    var(--c-juhong)             /* 2px */
--dancheong:     linear-gradient(90deg,#C65B3C 0 25%,#C79A3C 25% 50%,#3E7A6E 50% 75%,#2E4654 75% 100%)
```
대비: 본문/라벨 텍스트는 바탕 대비 **4.5:1 이상**(WCAG AA). `--text`(#2E4654) on `--surface`(#FBF4E3) ≈ 9:1 ✔.

### 1.3 간격 — 4px 기준 그리드 (Fluent/Material)
```
--space-0_5: 2px    --space-1: 4px     --space-2: 8px     --space-3: 12px
--space-4:  16px    --space-5: 20px    --space-6: 24px    --space-8: 32px
--space-10: 40px    --space-12: 48px   --space-16: 64px
```
규칙: 패딩·간격·마진은 **반드시 위 값 중 하나**. 2px는 헤어라인 인셋 전용.

### 1.4 서체 · 타입 스케일
```
--font-display: "Jua"            /* 로고·수치·타이틀 (둥근 한글, 코지) */
--font-caption: "Gowun Batang"   /* 설명·보조 (세리프, 전통 질감) */
--font-body:    "Noto Sans KR"   /* 본문·UI 라벨 */
```
| 역할 | 폰트 | 크기/행간 | 용도 |
|---|---|---|---|
| display | Jua | 34/40 | 로고 |
| title-lg | Jua | 24/30 | 패널 제목 |
| title | Jua | 18/24 | 섹션·탭 |
| body-lg | Noto | 16/24 | 본문 |
| body | Noto | 14/22 | 기본 UI |
| label | Noto 600 | 12/16 | 라벨 |
| caption | Gowun Batang | 12/18 | 설명 |
| micro | Noto | 10/14 | HUD 칩(게임 HUD 예외, 아래 §4) |

### 1.5 모서리 둥글기 (코지)
```
--r-xs: 8px   --r-sm: 13px   --r-md: 18px   --r-lg: 24px   --r-pill: 999px
```

### 1.6 그림자 (따뜻한 먹-브라운, 소프트)
```
--sh-sm: 0 4px 14px rgba(46,42,30,.14)
--sh-md: 0 16px 40px rgba(46,42,30,.22)
--sh-lg: 0 30px 66px rgba(40,34,20,.34)
```

### 1.7 컴포넌트 크기
```
--btn-h: 44px            /* Apple 44 / Material 48 → 44, 최소 터치 타깃 */
--tap-min: 44px          /* 모든 인터랙티브 요소 최소 44×44 */
--tile-sm: 40px  --tile: 44px  --tile-lg: 46px   /* 아이콘 타일 */
--chip-pad: var(--space-2)        /* HUD 칩 패딩 */
--panel-pad: var(--space-4)       /* 패널 본문 패딩 */
--icon: 24px  --icon-sm: 16px  --icon-lg: 32px
```

### 1.8 모션 (Material 지속·완화)
```
--dur-fast: 120ms   --dur-base: 250ms   --dur-slow: 500ms
--ease-std: cubic-bezier(.2,.8,.25,1)
--ease-out: cubic-bezier(.3,.8,.3,1)
```
루프 앰비언트: 빛 스침 6s, 주문 팝업 9s, 게이지 3.4s, 김 2.4s. **`prefers-reduced-motion` 반드시 지원.**

### 1.9 상태(State) 규칙
- hover: `translateY(-1~-3px)` + `brightness(1.04)` (`--dur-fast`)
- active: `scale(.98)`
- focus-visible: `--focus-ring` 2px outline (키보드 접근)
- disabled: `opacity .45`, 포인터 없음
- alert/품절: `--danger` 보더 + 아이콘

---

## 2. 그리드 · 레이아웃

- **문서/컴패니언 페이지(이 목업 등):** 12컬럼 유동, 거터 `--space-6`.
- **게임 HUD(인게임):** 절대좌표 금지. **앵커 + 플로우**(game-ui-ux 원칙) — 모서리 앵커, 16:9 기준.
  - 좌상단: 요리+재료 / 우상단: 재화 / 상단중앙: 주문 토스트 / 중앙하단: 조리 게이지.
  - **세이프 에어리어 인셋** `--space-4` (모서리 잘림 방지).

### 2.1 브레이크포인트 (Material 정렬)
```
mobile:  ≤ 599px
tablet:  600–1239px
desktop: ≥ 1240px
```
게임 렌더 타깃은 **1920×1080(16:9)**; 다른 종횡비는 "확대(expand)"로 HUD를 모서리로 앵커.
문서 페이지는 위 브레이크포인트로 반응형(≤760에서 레전드 1열, 툴바 줄바꿈).

---

## 3. 컴포넌트 규격 (요약)

| 컴포넌트 | 토큰 적용 |
|---|---|
| 글래스 칩/패널 | `--surface-glass` + blur16 + `--border` 1.5px + `--sh-md` + 한지 점 텍스처 |
| 요리+재료 카드 | 라운드 `--r-md`, 아이콘 타일 `--tile-sm`, 라벨 micro, 아이콘 아래 이름 |
| 재화 칩 | `--highlight` 금화, Jua 18, 우상단 앵커 |
| 버튼(주) | `--accent` 그라데, `--on-accent`, h`--btn-h`, `--r-sm` |
| 태블릿 | 남청 베젤, 단청 띠(`--dancheong` 3px), 앱 그리드 4열, 타일 `--tile-lg` |
| 주문 토스트 | `--danger` 보더, 상단중앙, 팝업 모션 |

상세 외형·모션은 레퍼런스 구현 `Docs/yummy-ui-mockup.html` 참고(라이브 프로토타입).

---

## 4. 게임 HUD 예외 (문서화된 일탈)

엔터프라이즈 가이드라인과 다르게 **의도적으로** 허용하는 것:
- **micro 10px 라벨**: HUD 칩은 몰입을 위해 최소화 — 단, 아이콘과 쌍으로만 쓰고 단독 정보 전달 금지.
- **반투명 패널**: 가독 대비는 글래스 뒤 블러+불투명도 .52로 확보(텍스트는 항상 `--text`).
- **장식 모션 루프**: 생산성 앱은 지양하나, 게임 생동감을 위해 허용(reduced-motion 시 정지).

---

## 5. Unity 매핑 (구현 시)

- 색/간격/라운드/그림자 토큰 → `ScriptableObject` 테마(YummyHudSkin) 또는 UI 머티리얼 상수로 복제.
- 아이콘: 이 문서의 SVG를 고해상도 스프라이트로 내보내 TMP/Image에 사용.
- 모션: DOTween/Animator로 §1.8 지속·완화 동일 적용.
- HUD GameObject 이름 규약은 `BoxBarUI`/`PriceTablet`/`TakeoutCounter` 기대값 유지(또는 재배선).
