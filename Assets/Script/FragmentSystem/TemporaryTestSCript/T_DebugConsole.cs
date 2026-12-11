using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 디버그 콘솔. ` 키로 열고 닫고, 명령어 입력 후 Enter.
/// 입력하는 동안 마인크래프트처럼 자동완성 후보가 뜨고 ↑↓로 고르고 Tab으로 완성.
/// 에디터/개발 빌드에서 플레이 시작 시 자동으로 생성됨 (씬에 안 넣어도 됨).
/// 새 명령어는 Awake의 Register 한 줄로 추가.
/// </summary>
public class T_DebugConsole : MonoBehaviour
{
    public static bool IsOpen { get; private set; } // 열려 있으면 플레이어/인벤토리 입력 막음

    [Tooltip("frag로 꺼낼 수 있는 조각 원본. 비워두면 에디터에서 FragmentData 에셋을 전부 찾아서 채움")]
    [SerializeField] private List<FragmentData> fragmentTemplates = new();
    [SerializeField] private int maxLogLines = 12;
    [SerializeField] private int maxSuggestions = 8;

    // suggest: 몇 번째 인자(0부터)를 입력 중인지 받아서 (넣을 값, 옆에 보여줄 설명) 후보를 돌려줌
    private readonly Dictionary<string, (string usage, Action<string[]> run, Func<int, IEnumerable<(string value, string desc)>> suggest)> commands = new();
    private readonly List<string> log = new();
    private string input = "";
    private int selected;           // 후보 중 고른 것
    private bool moveCaretToEnd;    // Tab으로 완성한 뒤 커서를 끝으로
    private GUIStyle labelStyle, inputStyle, selectedStyle, hintStyle;

    // ponytail: 치트키가 모든 빌드에서 켜짐. 출시 전에 #if UNITY_EDITOR || DEVELOPMENT_BUILD 로 다시 감싸기
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        IsOpen = false; // Domain Reload가 꺼져 있어서 static 값을 직접 초기화
        PlayerHealth.Invincible = false;
        if (FindAnyObjectByType<T_DebugConsole>() == null)
            new GameObject("DebugConsole").AddComponent<T_DebugConsole>();
    }

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
#if UNITY_EDITOR
        if (fragmentTemplates.Count == 0)
            fragmentTemplates = UnityEditor.AssetDatabase.FindAssets("t:FragmentData")
                .Select(guid => UnityEditor.AssetDatabase.LoadAssetAtPath<FragmentData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)))
                .Where(f => f != null)
                .ToList();
#endif
        if (fragmentTemplates.Count == 0) fragmentTemplates = Resources.LoadAll<FragmentData>("Fragments").ToList(); // 개발 빌드
        Register("help", "help : 명령어 목록", _ =>
        {
            foreach (var c in commands.Values) Print(c.usage);
        });
        Register("list", "list : 꺼낼 수 있는 조각(능력) 목록", _ =>
        {
            foreach (var f in fragmentTemplates) Print($"{Token(f.name)}  {Describe(f)}");
        });
        Register("frag", "frag <이름> [개수=1] : 십자가 조각을 인벤토리에 바로 넣음", SpawnFragments,
            arg => arg == 0 ? fragmentTemplates.Select(f => (Token(f.name), Describe(f))) : null);
        Register("clear", "clear : 로그 지우기", _ => log.Clear());
    }

    void Register(string name, string usage, Action<string[]> run,
        Func<int, IEnumerable<(string, string)>> suggest = null) => commands[name] = (usage, run, suggest);

    void Update()
    {
        CheckCheatKeys();
        if (!Input.GetKeyDown(KeyCode.BackQuote)) return;
        IsOpen = !IsOpen;
        input = "";
    }

    // ───────────────────────── 치트키 ─────────────────────────
    // F1: 조각 묶음 → 인벤토리 / F2: 무적 켜고 끄기 / F3: 다음 방 / F4: 다음 챕터 / F5: 게임 클리어 (승리 만화)

    // 등 뒤 사격, 분열, 튕김횟수++, 콤보++, 추가 화상 딜, 흡혈 독(독 회복)
    static readonly string[] cheatFragments = { "BackShot", "Split", "IncreaseBounce2", "ComboUp2", "FireExtraDamage", "VenomDrain" };

    void CheckCheatKeys()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            foreach (var n in cheatFragments) SpawnFragments(new[] { n });
            Notice("조각 6개 → 인벤토리");
        }
        if (Input.GetKeyDown(KeyCode.F2))
        {
            PlayerHealth.Invincible = !PlayerHealth.Invincible;
            Notice(PlayerHealth.Invincible ? "무적 ON" : "무적 OFF");
        }
        if (Input.GetKeyDown(KeyCode.F3)) SkipRoom();
        if (Input.GetKeyDown(KeyCode.F4)) SkipChapter();
        if (Input.GetKeyDown(KeyCode.F5)) { Print("게임 클리어"); EndingComic.Victory(); }
    }

    // 지금 방(켜져 있는 방 중 플레이어와 가장 가까운 것)에서 적이 남아 있어도 다음 방으로. 마지막(보스) 방이면 다음 챕터
    // 살아 있는 보스가 있으면 먼저 보스를 죽임 (사망 연출이 나옴). 한 번 더 누르면 다음 방/챕터
    void SkipRoom()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null) { Notice("플레이어가 없음"); return; }
        // 지렁이(창자) 보스가 1·2페이즈면 방을 넘기지 않고 꼬리 수정을 전부 깨서 3페이즈로
        var gut = FindObjectsByType<IntestineBossDirector>(FindObjectsSortMode.None)
            .FirstOrDefault(g => g.isActiveAndEnabled && !g.InPhase3 && !g.IsDying);
        var gems = gut != null ? FindObjectsByType<TailGem>(FindObjectsSortMode.None) : null;
        if (gems != null && gems.Length > 0)
        {
            foreach (var gem in gems) gem.GetComponent<EnemyHealth>()?.Kill();
            Notice("보스 3페이즈");
            return;
        }
        var boss = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).FirstOrDefault(e => EndingComic.IsBoss(e) && !e.IsDead);
        if (boss != null) { boss.Kill(); Notice("보스 처치"); return; }
        var room = FindObjectsByType<RoomController>(FindObjectsSortMode.None)
            .OrderBy(r => (r.transform.position - player.transform.position).sqrMagnitude)
            .FirstOrDefault();
        if (room == null) { Notice("방이 없음"); return; }
        FallingDebris.ClearAll();
        room.MovePlayerToNextRoom(player, force: true);
        Notice("스테이지 스킵");
    }

    void SkipChapter()
    {
        var mapGen = FindAnyObjectByType<MapGenerator>();
        if (mapGen == null) { Notice("MapGenerator가 없음"); return; }
        if (mapGen.currentStage >= mapGen.maxStage) { Notice("마지막 챕터"); return; }
        FallingDebris.ClearAll();
        mapGen.GoToNextStage();
        Notice($"챕터 스킵 → {mapGen.currentStage}챕터");
    }

    // 콘솔 로그 + 플레이어 머리 위에 잠깐 글자
    void Notice(string msg)
    {
        Print(msg);
        var player = GameObject.FindWithTag("Player");
        if (player != null) EnemyHealth.Popup(msg, player.transform.position + Vector3.up * 2f, Color.yellow);
    }

    // ───────────────────────── 명령어 ─────────────────────────

    void SpawnFragments(string[] args)
    {
        if (args.Length == 0) { Print("사용법: frag <이름> [개수]  (이름은 Tab 자동완성)"); return; }

        var template = FindTemplate(args[0]);
        if (template == null) { Print($"'{args[0]}' 조각이 없음. list로 확인"); return; }

        int count = args.Length > 1 && int.TryParse(args[1], out var c) ? Mathf.Clamp(c, 1, 50) : 1;

        var inventory = FindAnyObjectByType<InventoryManager>(); // Inst는 없으면 에러 로그라 여기선 직접 찾음
        if (inventory == null) { Print("InventoryManager가 없음 (씬에 FragmentManager 오브젝트가 있어야 함)"); return; }

        for (int i = 0; i < count; i++) inventory.Add(FragmentData.CreateFrom(template));
        Print($"{template.name} x{count} → 인벤토리. I로 열어서 설치");
    }

    // 에셋 이름에 공백이 있으면 명령어에서 끊기니까 _로 바꿔서 씀
    static string Token(string s) => s.Replace(' ', '_');

    // 자동완성 옆 설명: 무슨 능력인지 (trigger → effect)
    static string Describe(FragmentData f)
    {
        string effects = f.effects == null ? "" : string.Join(", ", f.effects.Where(e => e != null).Select(e => e.name));
        return $"{f.displayName} | {f.trigger} → {(effects == "" ? "효과 없음" : effects)}";
    }

    // 에셋 이름/displayName으로 찾기: 정확히 같은 것 먼저, 없으면 앞부분이 같은 것
    FragmentData FindTemplate(string key) =>
        fragmentTemplates.FirstOrDefault(f => Matches(f, key, exact: true))
        ?? fragmentTemplates.FirstOrDefault(f => Matches(f, key, exact: false));

    static bool Matches(FragmentData f, string key, bool exact)
    {
        foreach (var s in new[] { f.name, f.displayName })
        {
            if (string.IsNullOrEmpty(s)) continue;
            string t = Token(s);
            if (exact ? t.Equals(key, StringComparison.OrdinalIgnoreCase)
                      : t.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    void Execute(string line)
    {
        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;
        Print("> " + line);
        if (commands.TryGetValue(parts[0].ToLowerInvariant(), out var cmd)) cmd.run(parts.Skip(1).ToArray());
        else Print($"모르는 명령어 '{parts[0]}'. help 입력");
    }

    void Print(string msg)
    {
        log.Add(msg);
        if (log.Count > maxLogLines) log.RemoveAt(0);
        Debug.Log("[Console] " + msg);
    }

    // ───────────────────────── 자동완성 ─────────────────────────

    // 지금 입력 중인 단어에 맞는 후보. 앞부분이 같은 것 먼저, 그다음 중간에 들어 있는 것
    List<(string value, string desc)> GetSuggestions()
    {
        var parts = input.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        bool newWord = input.Length == 0 || input.EndsWith(" ");
        int wordIndex = newWord ? parts.Length : parts.Length - 1;
        string current = newWord ? "" : parts[parts.Length - 1];

        IEnumerable<(string value, string desc)> pool;
        if (wordIndex == 0)
            pool = commands.Select(kv => (kv.Key, kv.Value.usage));
        else if (commands.TryGetValue(parts[0].ToLowerInvariant(), out var cmd) && cmd.suggest != null)
            pool = cmd.suggest(wordIndex - 1);
        else
            pool = null;
        if (pool == null) return new List<(string, string)>();

        var list = pool.Where(p => !p.value.Equals(current, StringComparison.OrdinalIgnoreCase)).ToList(); // 이미 다 친 건 숨김
        return list.Where(p => p.value.StartsWith(current, StringComparison.OrdinalIgnoreCase))
            .Concat(list.Where(p => !p.value.StartsWith(current, StringComparison.OrdinalIgnoreCase)
                                    && p.value.IndexOf(current, StringComparison.OrdinalIgnoreCase) >= 0))
            .Take(maxSuggestions)
            .ToList();
    }

    // 입력 중인 단어를 후보로 바꾸고 다음 인자를 바로 칠 수 있게 공백 추가
    void Complete(string value)
    {
        int cut = input.EndsWith(" ") ? input.Length : input.LastIndexOf(' ') + 1;
        input = input.Substring(0, cut) + value + " ";
        selected = 0;
        moveCaretToEnd = true;
    }

    // 입력한 명령어의 사용법 (후보가 없을 때 회색으로 보여줌)
    string CurrentUsage()
    {
        var parts = input.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 && commands.TryGetValue(parts[0].ToLowerInvariant(), out var cmd) ? cmd.usage : null;
    }

    // ───────────────────────── 화면 (IMGUI) ─────────────────────────

    void OnGUI()
    {
        if (!IsOpen) return;
        labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, richText = false };
        inputStyle ??= new GUIStyle(GUI.skin.textField) { fontSize = 16 };
        selectedStyle ??= new GUIStyle(labelStyle) { normal = { textColor = Color.yellow } };
        hintStyle ??= new GUIStyle(labelStyle) { normal = { textColor = new Color(1f, 1f, 1f, 0.5f) } };

        var suggestions = GetSuggestions();
        selected = suggestions.Count == 0 ? 0 : Mathf.Clamp(selected, 0, suggestions.Count - 1);

        var e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                Execute(input);
                input = "";
                selected = 0;
                e.Use();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                IsOpen = false;
                e.Use();
                return;
            }
            else if (e.keyCode == KeyCode.Tab || e.character == '\t') // Tab은 포커스 이동 대신 완성
            {
                if (e.keyCode == KeyCode.Tab && suggestions.Count > 0) Complete(suggestions[selected].value);
                e.Use();
            }
            else if (e.keyCode == KeyCode.UpArrow && suggestions.Count > 0)
            {
                selected = (selected - 1 + suggestions.Count) % suggestions.Count;
                e.Use();
            }
            else if (e.keyCode == KeyCode.DownArrow && suggestions.Count > 0)
            {
                selected = (selected + 1) % suggestions.Count;
                e.Use();
            }
        }

        // 아래에서부터: 입력칸 → 자동완성 후보(또는 사용법) → 로그
        const float lineH = 22f, pad = 10f;
        float width = Screen.width - pad * 2;
        float inputY = Screen.height - lineH - pad;
        string usage = suggestions.Count == 0 ? CurrentUsage() : null;
        int hintLines = suggestions.Count > 0 ? suggestions.Count : usage != null ? 1 : 0;
        float hintTop = inputY - lineH * hintLines;
        float logTop = hintTop - lineH * log.Count;

        GUI.Box(new Rect(pad, logTop - pad, width, Screen.height - logTop), GUIContent.none); // 배경
        for (int i = 0; i < log.Count; i++)
            GUI.Label(new Rect(pad * 2, logTop + i * lineH, width, lineH), log[i], labelStyle);

        if (suggestions.Count > 0)
        {
            GUI.Box(new Rect(pad, hintTop, width, lineH * hintLines), GUIContent.none); // 후보 영역 한 겹 더 어둡게
            for (int i = 0; i < suggestions.Count; i++)
            {
                var (value, desc) = suggestions[i];
                var style = i == selected ? selectedStyle : labelStyle;
                float y = hintTop + i * lineH;
                GUI.Label(new Rect(pad * 2, y, 260f, lineH), value, style);
                GUI.Label(new Rect(pad * 2 + 270f, y, width - 280f, lineH), desc, hintStyle);
            }
        }
        else if (usage != null)
        {
            GUI.Label(new Rect(pad * 2, hintTop, width, lineH), usage, hintStyle);
        }

        GUI.SetNextControlName("DebugInput");
        string typed = GUI.TextField(new Rect(pad, inputY, width, lineH), input, inputStyle).Replace("`", ""); // 여는 키 글자 제거
        if (typed != input) selected = 0; // 글자가 바뀌면 첫 후보부터
        input = typed;
        GUI.FocusControl("DebugInput");

        if (moveCaretToEnd && e.type == EventType.Repaint)
        {
            var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
            editor.text = input;
            editor.MoveTextEnd();
            moveCaretToEnd = false;
        }
    }
}
