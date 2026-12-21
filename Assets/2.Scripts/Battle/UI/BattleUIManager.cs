using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleUIManager : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private Canvas _canvas;
    [SerializeField] private RectTransform _enemyHud;
    [SerializeField, Range(.1f,.25f)] private float _topRatio = .15f;
    [SerializeField, Range(.15f,.32f)] private float _bottomRatio = .22f;
    [SerializeField] private Sprite _sampleLoot;
    [SerializeField] private Font _skillFont;
    private SkillTable.Row _pending;
    private Button _defend;
    // 추가: 반복 조회를 줄이기 위해 화면 구성 요소와 선택 표시를 한 번만 연결한다.
    private Text _feedback, _phaseText, _resultTitle, _attackLabel;
    private Image _allyPanel, _enemyPanel;
    private RectTransform _allyRing, _enemyRing, _allyArrow, _enemyArrow, _skillSlots, _skillTemplate;
    private Font _runtimeFont;
    private Rect _lastSafeArea;
    private Vector2 _lastScreen, _lastRatios;
    private BattlePhase _lastPhase;
    private (BattleUIState state, GuardEmployee actor, bool available)? _commandState;
    private static readonly Color TargetColor = new Color32(255, 97, 87, 255);
    private float _feedbackUntil;
    private int _feedbackFrame;

    private BattleManager _battle;
    private RectTransform _safe, _top, _bottom, _world, _allies, _enemies, _action, _result;
    private Button _attack, _special, _auto;
    private Text _autoLabel;
    private Color _autoIdle, _autoTextIdle;
    private bool? _displayedAuto;
    private readonly List<SkillView> _skills = new();
    private sealed class SkillView
    {
        public Button Button;
        public Text Label;
        public SkillTable.Row Skill;
    }
    private readonly List<EnemyView> _views = new();
    private bool _ready;
    private int _lockedFrame = -1;
    private static readonly Color Selected = new Color32(255,206,93,255);
    private static readonly Color Idle = new Color32(43,60,86,255);
    public BattleUIState State { get; private set; }


    private readonly List<GuardView> _guards = new();
    private Image _portrait;
    private Text _portraitLabel;
    private Transform _commands, _skillMenu;

    private sealed class GuardView
    {
        public GuardEmployee Unit;
        public Transform Anchor;
        public Button Icon, Card;
        public Image Face, Avatar;
        public StatBar HP, SP;
    }

    private sealed class StatBar
    {
        private readonly RectTransform _fill;
        private readonly Text _text;
        private readonly string _prefix;
        private int _value = -1;
        private int _max = -1;

        public StatBar(Transform parent, string name, string prefix = "")
        {
            var bar = parent.Find(name);
            _fill = Child(bar, "Fill");
            _text = Label(bar);
            _prefix = prefix;
        }

        public void Refresh(int value, int max)
        {
            if (value == _value && max == _max) return;
            _value = value;
            _max = max;
            _fill.anchorMax = new Vector2(max > 0 ? (float)value / max : 0, 1);
            _text.text = $"{_prefix}{value}/{max}";
        }
    }

    private sealed class EnemyView
    {
        public EnemyBase Unit;
        public Transform Anchor;
        public RectTransform Hud;
        public Image Icon;
        public StatBar HP;
        public Text Weakness;
        public BattleKnowledgeController.Entry Knowledge;
        public AttributeType DisplayedWeakness;
        public bool Defeated;
    }

    private bool Interactive => !_battle.AutoMode && _battle.Turns.Phase == BattlePhase.Allies &&
        _lockedFrame != Time.frameCount && State != BattleUIState.Executing;

    private static RectTransform Child(Transform parent, string path) => (RectTransform)parent.Find(path);
    private static Button ButtonAt(Transform parent, string path) => parent.Find(path).GetComponent<Button>();
    private static Text Label(Transform parent, string path = "Label") => parent.Find(path).GetComponent<Text>();

    private void Awake()
    {
        _battle = GetComponent<BattleManager>();
        if (!_camera || !_canvas || !_enemyHud)
        {
            Debug.LogError("BattleUIManager의 Camera, Canvas, Enemy Hud 연결을 확인하세요.");
            enabled = false;
            return;
        }

        _canvas.transform.Find("FieldInput").GetComponent<BattleFieldInput>().Owner = this;
        _world = Child(_canvas.transform,"EnemyWorldUIContainer");
        _safe = Child(_canvas.transform,"SafeArea");
        _top = Child(_safe,"TopPanel");
        _auto = ButtonAt(_top, "AutoButton");
        _autoLabel = Label(_auto.transform);
        _autoIdle = _auto.image.color;
        _autoTextIdle = _autoLabel.color;
        _auto.onClick.AddListener(ToggleAuto);
        _bottom = Child(_safe,"BottomPanel");
        _result = Child(_safe,"ResultPanel");
        _allies = Child(_top,"BattleStatusPanel/AllyStatusContainer");
        _enemies = Child(_top,"BattleStatusPanel/EnemyStatusContainer");
        _action = Child(_bottom,"ActionPanel");
        _portrait = _action.Find("SelectedEmployeePortrait").GetComponent<Image>();
        _portraitLabel = Label(_portrait.transform);
        _commands = _action.Find("CommandMenu");
        _skillMenu = _action.Find("SkillMenu");
        _attack = ButtonAt(_action,"CommandMenu/NormalAttackButton");
        _special = ButtonAt(_action,"CommandMenu/SpecialAttackButton");
        _attack.onClick.AddListener(Attack);
        _defend = ButtonAt(_commands, "DefenseButton");
        _defend.onClick.AddListener(() =>
        {
            if (Interactive && State == BattleUIState.CommandSelect && _battle.Turns.CanAct(_battle.Allies.Selected))
                Execute(null, true);
        });
        if (!_skillFont)
            _skillFont = _runtimeFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "Arial" }, 24);
        ApplyFont(_safe);
        _phaseText = Label(_top,"BattleStatusPanel/PhaseText");
        _resultTitle = Label(_result,"Title");
        _attackLabel = Label(_attack.transform);
        _allyPanel = _allies.GetComponent<Image>();
        _enemyPanel = _enemies.GetComponent<Image>();
        _skillSlots = Child(_skillMenu,"SkillButtonContainer");
        _skillTemplate = Child(_skillSlots,"Template");
        _allyRing = Child(_world,"AllyRing");
        _enemyRing = Child(_world,"EnemyRing");
        _allyRing.GetComponent<BattleSelectionRing>().color = Selected;
        _enemyRing.GetComponent<BattleSelectionRing>().color = TargetColor;
        _allyArrow = BattleSelectionRing.CreateArrow(_world,"SelectedAlly",Selected);
        _enemyArrow = BattleSelectionRing.CreateArrow(_world,"SelectedEnemy",TargetColor);
        _feedback = Instantiate(_phaseText, _safe);
        _feedback.name = "BattleFeedback";
        _feedback.raycastTarget = false;
        _feedback.alignment = TextAnchor.MiddleCenter;
        _feedback.color = Selected;
        _feedback.gameObject.AddComponent<Outline>();
        _feedback.supportRichText = true;
        _feedback.resizeTextForBestFit = true;
        _feedback.resizeTextMaxSize = 28;
        _feedback.resizeTextMinSize = 9;
        var banner = _feedback.rectTransform;
        banner.anchorMin = new Vector2(.05f, 1 - _topRatio - .08f);
        banner.anchorMax = new Vector2(.95f, 1 - _topRatio);
        banner.offsetMin = banner.offsetMax = Vector2.zero;
        _feedback.text = "";
        _special.onClick.AddListener(() =>
        {
            if (Interactive && _battle.Turns.CanAct(_battle.Allies.Selected))
            {
                _pending = null;
                BindSkills(_battle.Allies.Selected);
                State = BattleUIState.SkillSelect;
            }
        });
        ButtonAt(_action,"SkillMenu/SpecialAttackBackButton").onClick.AddListener(() =>
        {
            if (Interactive) State = BattleUIState.CommandSelect;
        });
        ButtonAt(_result,"Confirm").onClick.AddListener(_battle.Confirm);
        SetVisible(false);
    }

    private void ApplyFont(Transform root)
    {
        if (!_skillFont) return;
        foreach (var label in root.GetComponentsInChildren<Text>(true))
            label.font = _skillFont;
    }

    // 추가: 자동 모드 전환 시 수동으로 고르던 기술은 비용 없이 취소한다.
    private void ToggleAuto()
    {
        if (!_ready || _lockedFrame == Time.frameCount) return;
        _battle.SetAuto(!_battle.AutoMode);
        _pending = null;
        _lockedFrame = Time.frameCount;
        State = _battle.Turns.Phase == BattlePhase.Allies
            ? BattleUIState.CommandSelect : BattleUIState.Executing;
    }

    private void RefreshAuto(BattlePhase phase)
    {
        _auto.interactable = phase == BattlePhase.Allies || phase == BattlePhase.Enemies;
        bool active = _battle.AutoMode;
        if (_displayedAuto == active) return;
        _displayedAuto = active;
        _autoLabel.text = active ? "자동 중" : "자동";
        _autoLabel.color = active ? Idle : _autoTextIdle;
        _auto.image.color = active ? Selected : _autoIdle;
    }

    private void OnDestroy()
    {
        if (_runtimeFont) Destroy(_runtimeFont);
    }

    private void SetVisible(bool visible)
    {
        if (_safe.gameObject.activeSelf != visible) _safe.gameObject.SetActive(visible);
        if (_world.gameObject.activeSelf != visible) _world.gameObject.SetActive(visible);
    }

    public void ResetEncounter()
    {
        if (!_ready) return;
        SetVisible(false);
        foreach (var guard in _guards)
        {
            guard.Icon.onClick.RemoveAllListeners();
            guard.Card.onClick.RemoveAllListeners();
        }
        foreach (var view in _views)
        {
            Destroy(view.Icon.gameObject);
            Destroy(view.Hud.gameObject);
        }
        foreach (var view in _skills)
        {
            view.Skill = null;
            view.Button.gameObject.SetActive(false);
        }
        _guards.Clear();
        _views.Clear();
        _commandState = null;
        _lastPhase = BattlePhase.Idle;
        _lastScreen = Vector2.zero;
        _feedbackUntil = 0;
        _feedbackFrame = -1;
        _pending = null;
        _ready = false;
        _lockedFrame = -1;
        State = BattleUIState.CommandSelect;
    }

    private void Bind()
    {
        _ready = true;
        SetVisible(true);
        BindGuards();
        BindEnemies();
        _allyArrow.SetAsLastSibling();
        _enemyArrow.SetAsLastSibling();
    }

    private void BindGuards()
    {
        for (int i = 0; i < _battle.Allies.Members.Count; i++)
        {
            var guard = _battle.Allies.Members[i];
            var icon = ButtonAt(_allies, "Guard" + i);
            var card = ButtonAt(_bottom, "EmployeeStatusContainer/Guard" + i);
            icon.onClick.AddListener(() => Select(guard));
            card.onClick.AddListener(() => Select(guard));
            _guards.Add(new GuardView
            {
                Unit = guard, Anchor = guard.transform.Find("UIAnchor"), Icon = icon, Card = card,
                Face = icon.transform.Find("Portrait").GetComponent<Image>(),
                Avatar = card.transform.Find("Portrait").GetComponent<Image>(),
                HP = new StatBar(card.transform, "HP", "체력 "),
                SP = new StatBar(card.transform, "SP", "기력 ")
            });
        }
    }

    private void BindEnemies()
    {
        var units = _battle.Enemies.Members;
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            var icon = Instantiate(Child(_enemies,"Template"),_enemies);
            icon.name = "Enemy_" + unit.GetInstanceID();
            icon.anchorMin = icon.anchorMax = new Vector2((i+.5f)/units.Count,.5f);
            icon.sizeDelta = Vector2.one * Mathf.Min(48, 250f/units.Count);
            icon.gameObject.SetActive(true);
            var hud = Instantiate(_enemyHud,_world);
            hud.name = icon.name;
            ApplyFont(hud);
            var badge = hud.Find("Weakness").GetComponent<Image>();
            badge.sprite = null;
            badge.color = Idle;
            var text = Label(badge.transform);
            text.color = Color.white;
            text.text = "?";
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 10;
            text.resizeTextMaxSize = 24;
            _views.Add(new EnemyView { Unit = unit, Anchor = unit.transform.Find("UIAnchor"),
                Knowledge = _battle.Knowledge.Find(unit), Weakness = text,
                Icon = icon.GetComponent<Image>(), Hud = hud, HP = new StatBar(hud, "HP") });
        }
    }

    // 추가: 가장 많은 기술 수만큼만 버튼을 생성하고 직원 변경 시 내용만 교체한다.
    private void BindSkills(GuardEmployee guard)
    {
        int count = guard.Skills.Length;
        while (_skills.Count < count)
        {
            var rect = Instantiate(_skillTemplate, _skillSlots);
            var view = new SkillView { Button = rect.GetComponent<Button>(), Label = Label(rect) };
            view.Label.resizeTextForBestFit = true;
            view.Label.resizeTextMinSize = 8;
            view.Button.onClick.AddListener(() => ChooseSkill(view));
            _skills.Add(view);
        }
        for (int i = 0; i < _skills.Count; i++)
        {
            var view = _skills[i];
            view.Button.gameObject.SetActive(i < count);
            if (i >= count) { view.Skill = null; continue; }
            var skill = guard.Skills[i];
            var rect = (RectTransform)view.Button.transform;
            rect.anchorMin = new Vector2((i+.02f)/count,.1f);
            rect.anchorMax = new Vector2((i+.98f)/count,.9f);
            view.Button.interactable = guard.Stats.SP >= skill.SPCost;
            if (view.Skill == skill) continue;
            view.Skill = skill;
            rect.name = "Skill" + skill.ID;
            view.Label.text = $"{skill.Name}\n기력 {skill.SPCost}";
        }
    }

    private void ChooseSkill(SkillView view)
    {
        if (!Interactive || State != BattleUIState.SkillSelect || !view.Button.interactable ||
            view.Skill == null || !_battle.Turns.CanAct(_battle.Allies.Selected)) return;
        // 미리 선택한 적이 살아 있다면 일반 공격과 동일하게 바로 실행한다.
        if (view.Skill.TargetType == SkillTarget.SingleEnemy && !_battle.CanAttack)
        {
            _pending = view.Skill;
            State = BattleUIState.TargetSelect;
        }
        else Execute(view.Skill);
    }

    public void ShowFeedback(string message)
    {
        if (_feedbackFrame != Time.frameCount) _feedback.text = "";
        _feedbackFrame = Time.frameCount;
        if (!_feedback.text.Contains(message))
        {
            string label = message == BattleActionController.BonusFeedback
                ? $"<size=34>{message}</size>" : message;
            _feedback.text += (_feedback.text.Length == 0 ? "" : "   ") + label;
        }
        _feedbackUntil = Time.unscaledTime + 1.1f;
    }

    private void Select(GuardEmployee guard)
    {
        if (!Interactive || !_battle.Turns.CanAct(guard)) return;
        _pending = null;
        _battle.SelectGuard(guard);
        State = BattleUIState.CommandSelect;
    }

    public void Pick(Vector2 point)
    {
        if (!_ready || !Interactive || !_camera.pixelRect.Contains(point) ||
            !Physics.Raycast(_camera.ScreenPointToRay(point),out var hit)) return;

        var guard = hit.collider.GetComponentInParent<GuardEmployee>();
        if (guard) Select(guard);
        var enemy = hit.collider.GetComponentInParent<EnemyBase>();
        if (!enemy || !enemy.Stats.Alive) return;
        _battle.SelectEnemy(enemy);
        if (State == BattleUIState.TargetSelect && _battle.CanAttack)
            Execute(_pending);
    }

    private void Attack()
    {
        if (!Interactive || !_battle.Turns.CanAct(_battle.Allies.Selected)) return;
        _pending = null;
        if (!_battle.CanAttack)
        {
            State = State == BattleUIState.TargetSelect ? BattleUIState.CommandSelect : BattleUIState.TargetSelect;
            return;
        }
        Execute(null);
    }

    private void Execute(SkillTable.Row skill, bool defend = false)
    {
        _pending = null;
        _lockedFrame = Time.frameCount;
        State = BattleUIState.Executing;
        if (defend) _battle.Defend();
        else _battle.UseSkill(skill);
    }

    private void LateUpdate()
    {
        var phase = _battle.Turns.Phase;
        if (phase == BattlePhase.Idle || phase == BattlePhase.Closed)
        {
            SetVisible(false);
            return;
        }
        if (!_ready) Bind();

        bool feedback = Time.unscaledTime < _feedbackUntil;
        if (_feedback.gameObject.activeSelf != feedback) _feedback.gameObject.SetActive(feedback);
        UpdateLayout();
        UpdatePhase(phase);
        RefreshAuto(phase);
        UpdateGuards();
        UpdateCommands();
        UpdateEnemies();
    }

    private void UpdateLayout()
    {
        Vector2 screen = new Vector2(Screen.width,Screen.height);
        Rect area = Screen.safeArea;
        var ratios = new Vector2(_topRatio, _bottomRatio);
        if (_lastScreen == screen && _lastSafeArea == area && _lastRatios == ratios) return;
        _lastScreen = screen;
        _lastSafeArea = area;
        _lastRatios = ratios;
        _safe.anchorMin = area.min / screen;
        _safe.anchorMax = area.max / screen;
        _top.anchorMin = new Vector2(0,1-_topRatio);
        _bottom.anchorMax = new Vector2(1,_bottomRatio);
        Rect viewport = new Rect(_safe.anchorMin,_safe.anchorMax - _safe.anchorMin);
        viewport.y += viewport.height * _bottomRatio;
        viewport.height *= 1 - _bottomRatio - _topRatio;
        if (_camera.rect != viewport) _camera.rect = viewport;
    }

    private void UpdatePhase(BattlePhase phase)
    {
        bool result = phase == BattlePhase.Result;
        if (result) State = BattleUIState.Result;
        else if (phase == BattlePhase.Enemies) State = BattleUIState.Executing;
        else if (State == BattleUIState.Executing && _lockedFrame != Time.frameCount)
            State = BattleUIState.CommandSelect;

        if (_lastPhase == phase) return;
        _lastPhase = phase;
        _result.gameObject.SetActive(result);
        _action.gameObject.SetActive(!result);
        if (result)
            _resultTitle.text = _battle.Result.Outcome == BattleResultType.Victory ? "승리" : "패배";

        bool alliesTurn = phase == BattlePhase.Allies;
        _phaseText.text = result ? "전투 결과" : alliesTurn ? "아군 차례" : "적군 차례";
        _allyPanel.color = alliesTurn ? new Color32(27,110,104,255) : Idle;
        _enemyPanel.color = phase == BattlePhase.Enemies ? new Color32(157,54,75,255) : Idle;
    }

    private static void SetAlpha(Image image, float alpha)
    {
        var tint = image.color;
        tint.a = alpha;
        image.color = tint;
    }

    private void UpdateGuards()
    {
        var selected = _battle.Allies.Selected;
        Transform anchor = null;
        foreach (var view in _guards)
        {
            var guard = view.Unit;
            bool available = Interactive && _battle.Turns.CanAct(guard);
            view.Icon.interactable = view.Card.interactable = available;
            view.Icon.image.color = view.Card.image.color = guard == selected ? Selected : Idle;
            float alpha = !guard.Stats.Alive ? .12f : available ? 1 : .38f;
            SetAlpha(view.Face, alpha);
            SetAlpha(view.Avatar, alpha);
            view.HP.Refresh(guard.Stats.HP, guard.Stats.Base.MaxHP);
            view.SP.Refresh(guard.Stats.SP, guard.Stats.Base.MaxSP);
            if (selected != guard) continue;
            anchor = view.Anchor;
            _portrait.sprite = view.Avatar.sprite;
            _portrait.color = view.Avatar.color;
            _portraitLabel.text = guard.Label;
        }
        if (!selected)
        {
            _portrait.color = Idle;
            _portraitLabel.text = "-";
        }
        bool show = selected && selected.Stats.Alive && _battle.Turns.Phase == BattlePhase.Allies;
        Ring(_allyRing, show ? selected.transform : null);
        Arrow(_allyArrow, show ? anchor : null, 0);
    }

    private void UpdateCommands()
    {
        var selected = _battle.Allies.Selected;
        bool available = Interactive && _battle.Turns.CanAct(selected);
        if (_commandState.HasValue && _commandState.Value == (State, selected, available)) return;
        _commandState = (State, selected, available);
        bool skills = State == BattleUIState.SkillSelect;
        if (_lastPhase == BattlePhase.Allies)
            _phaseText.text = State == BattleUIState.TargetSelect ? "적 선택" :
                skills ? "기술 선택" : "아군 차례";
        _commands.gameObject.SetActive(!skills);
        _portrait.gameObject.SetActive(!skills);
        _skillMenu.gameObject.SetActive(skills);
        _attack.interactable = available;
        _special.interactable = _attack.interactable && selected.Skills.Length > 0;
        _defend.interactable = _attack.interactable && State == BattleUIState.CommandSelect;
        _attackLabel.text = State == BattleUIState.TargetSelect ? "대상 선택\n(취소)" : "일반 공격";
    }

    private void UpdateEnemies()
    {
        bool alliesTurn = _battle.Turns.Phase == BattlePhase.Allies;
        var target = _battle.Enemies.Selected;
        Ring(_enemyRing, target && alliesTurn ? target.transform : null);
        EnemyView selected = null;
        foreach (var view in _views)
        {
            if (view.Defeated) continue;
            var stats = view.Unit.Stats;
            if (!stats.Alive)
            {
                view.Defeated = true;
                view.Hud.gameObject.SetActive(false);
                view.Icon.color = _sampleLoot ? Color.white : Selected;
                view.Icon.sprite = _sampleLoot;
                if (_sampleLoot) view.Icon.rectTransform.localRotation = Quaternion.identity;
                else Label(view.Icon.transform).text = "$";
                continue;
            }
            if (view.Knowledge != null && view.DisplayedWeakness != view.Knowledge.Weakness)
            {
                view.DisplayedWeakness = view.Knowledge.Weakness;
                view.Weakness.text = view.DisplayedWeakness switch
                {
                    AttributeType.Sharp => "뾰족",
                    AttributeType.Squishy => "말랑",
                    AttributeType.Damp => "축축",
                    AttributeType.Fluffy => "보송",
                    AttributeType.Hard => "단단",
                    _ => "?"
                };
            }
            if (target == view.Unit && alliesTurn) selected = view;
            view.Icon.color = selected == view ? Selected : new Color32(241,86,91,255);
            if (view.Anchor && Place(view.Hud,view.Anchor.position))
                view.HP.Refresh(stats.HP, stats.Base.MaxHP);
            else view.Hud.gameObject.SetActive(false);
        }
        Arrow(_enemyArrow, selected?.Anchor, selected == null ? 0 : selected.Hud.rect.height);
    }

    // 추가: 양쪽 선택을 독립적으로 표시하고 적의 체력 바와 약점 아이콘 위로 띄운다.
    private void Arrow(RectTransform arrow, Transform anchor, float hudHeight)
    {
        if (!anchor || !Place(arrow, anchor.position, out var screenPoint))
        {
            arrow.gameObject.SetActive(false);
            return;
        }
        var local = arrow.localPosition;
        float bob = 8f * (1 + Mathf.Sin(Time.unscaledTime * 5f));
        float top = (_camera.pixelRect.yMax - screenPoint.y) / _canvas.scaleFactor;
        float offset = hudHeight + 8f;
        if (hudHeight > 0 && top < offset + arrow.rect.height + 16)
        {
            // 후열의 상단 여백이 부족하면 체력 바 옆으로 옮긴다.
            local.x += local.x > 0 ? -100 : 100;
            offset = 4;
        }
        local.y += Mathf.Min(offset + bob, top - arrow.rect.height);
        arrow.localPosition = local;
    }

    private bool Place(RectTransform r, Vector3 position) =>
        Place(r,position,out _);

    private bool Place(RectTransform r, Vector3 position, out Vector3 p)
    {
        p = _camera.WorldToScreenPoint(position);
        if (p.z <= 0 || !_camera.pixelRect.Contains(p)) return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_world,p,null,out var local);
        r.localPosition = local;
        if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
        return true;
    }

    private void Ring(RectTransform ring, Transform unit)
    {
        if (!unit || !Place(ring,unit.position,out var point))
        {
            ring.gameObject.SetActive(false);
            return;
        }
        float diameter = Vector3.Distance(point,
            _camera.WorldToScreenPoint(unit.position + _camera.transform.right * 1.55f)) / _canvas.scaleFactor;
        ring.sizeDelta = new Vector2(diameter,diameter * .62f);
    }
}
