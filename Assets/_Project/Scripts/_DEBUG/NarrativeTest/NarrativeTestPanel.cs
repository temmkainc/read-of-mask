using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Zenject;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// The narrative test scene's debug panel: switches between the game's places (each a scene of
/// its own, loaded on top of this one) and puts the player at the place's spawn point. No levels,
/// no sequences - just the places to walk around.
///
/// F1, F2... go to a place, F5 back to its spawn point, F4 hides the panel.
/// Launch with "-location 2" to start in the second place instead of the first.
/// </summary>
public class NarrativeTestPanel : MonoBehaviour
{
    [Serializable]
    public class Location
    {
        public string Title;
        public string ScenePath;
    }

    [SerializeField] private Location[] _locations = new Location[0];

    [Inject] private PlayerController _player;
    [Inject(Optional = true)] private EffectsContainer _effects;

    private int _current = -1;
    private bool _busy;
    private bool _shown = true;
    private Scene _loaded;
    private NarrativeTestLocation _location;
    private Texture2D _white;
    private GUIStyle _style;

    private static readonly Key[] LocationKeys = { Key.F1, Key.F2, Key.F3, Key.F6, Key.F7, Key.F8 };

    private void Start()
    {
        if (_locations.Length > 0)
            StartCoroutine(GoTo(StartIndex()));
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-selftest") >= 0)
            StartCoroutine(SelfTest());
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.f4Key.wasPressedThisFrame)
            _shown = !_shown;
        if (_busy)
            return;

        for (int i = 0; i < _locations.Length && i < LocationKeys.Length; i++)
            if (keyboard[LocationKeys[i]].wasPressedThisFrame)
            {
                StartCoroutine(GoTo(i));
                return;
            }

        if (keyboard.f5Key.wasPressedThisFrame)
            Respawn();
    }

    private IEnumerator GoTo(int index)
    {
        _busy = true;
        // a frame for the white cover to show before the old place goes
        yield return null;

        if (_loaded.IsValid() && _loaded.isLoaded)
            yield return SceneManager.UnloadSceneAsync(_loaded);

        string path = _locations[index].ScenePath;
#if UNITY_EDITOR
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
#else
        yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
#endif
        _loaded = SceneManager.GetSceneByPath(path);
        // the place's own ambient light, fog and sky
        SceneManager.SetActiveScene(_loaded);

        _location = null;
        foreach (var root in _loaded.GetRootGameObjects())
            if (root.TryGetComponent(out _location))
                break;
        if (_location != null)
            _location.Prepare();
        else
            Debug.LogWarning($"[NarrativeTest] {path} has no NarrativeTestLocation.");

        _current = index;
        Respawn();
        Debug.Log($"[NarrativeTest] In {_locations[index].Title}, at {_player.transform.position}.");
        yield return null;
        _busy = false;
        _effects?.FadeFromWhite(1.2f);
    }

    // "-selftest": goes through every place and back to the first, with a screenshot in each
    // (in the build's persistent data folder), then quits
    private IEnumerator SelfTest()
    {
        yield return new WaitForSeconds(6f);
        for (int step = 0; step <= _locations.Length; step++)
        {
            int index = step % _locations.Length;
            if (index != _current)
            {
                yield return GoTo(index);
                yield return new WaitForSeconds(4f);
            }
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, $"selftest_{step}_{index + 1}.png"));
            yield return new WaitForSeconds(1f);
        }
        Debug.Log("[NarrativeTest] Self-test done.");
        Application.Quit();
    }

    // "-location N" on the command line, counted from 1
    private int StartIndex()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-location" && int.TryParse(args[i + 1], out int n) && n >= 1 && n <= _locations.Length)
                return n - 1;
        return 0;
    }

    private void Respawn()
    {
        if (_location == null || _location.SpawnPoint == null)
            return;
        _player.Teleport(_location.SpawnPoint.position, _location.SpawnPoint.rotation);
    }

    private void OnGUI()
    {
        if (_white == null)
        {
            _white = Texture2D.whiteTexture;
            _style = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Overflow };
        }

        if (_busy)
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _white);
        if (!_shown)
            return;

        float scale = Screen.height / 1080f;
        _style.fontSize = Mathf.RoundToInt(20 * scale);
        var text = new System.Text.StringBuilder("<b>NARRATIVE TEST</b>\n");
        for (int i = 0; i < _locations.Length && i < LocationKeys.Length; i++)
        {
            string line = $"{LocationKeys[i]}   {_locations[i].Title}";
            text.AppendLine(i == _current ? $"<b>> {line}</b>" : $"   {line}");
        }
        text.Append("F5   back to spawn      F4   hide");

        var content = new GUIContent(text.ToString());
        var size = _style.CalcSize(content);
        size.x *= 1.1f;   // the bold line measures narrower than it draws
        float pad = 12 * scale;
        var box = new Rect(Screen.width - size.x - pad * 3, pad, size.x + pad * 2, size.y + pad * 2);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(box, _white);
        GUI.color = old;
        _style.normal.textColor = Color.white;
        GUI.Label(new Rect(box.x + pad, box.y + pad, size.x, size.y), content, _style);
    }

#if UNITY_EDITOR
    public void Setup(Location[] locations) => _locations = locations;
#endif
}
