using System;
using System.Collections.Generic;
using BattleTech;
using UnityEngine;
using UnityEngine.UI;

using Mods.BattletechUCU.Shared;

using Look = Mods.BattletechUCU.Shared.GameLook;

namespace Mods.BattletechUCU.BattleLog.Patches
{
    /// <summary>
    /// The log window (owner's design, 2026-12-10). It starts at the lower left. Point at it and a header appears: drag the
    /// header to move it, drag the corner grip to resize it, and click the button to collapse it to a small tab (click
    /// the tab to expand it again). While you drag or resize it has a solid background and a solid rectangle border; once
    /// you let go it turns transparent with no border, and only the lines show. Hover and use the mouse wheel to scroll
    /// back; the newest line is added at the top and pushes older ones down, which fade out as they reach the bottom edge
    /// (LogRules.Fade, sized from the window height). Position, size and collapse are kept in
    /// Unity PlayerPrefs. Only in battle.
    /// </summary>
    internal sealed class LogWindow : MonoBehaviour
    {
        static LogWindow _instance;
        static bool _failed;

        internal static void Ensure()
        {
            if (_instance != null || _failed) return;
            try
            {
                var go = new GameObject("Mods.BattletechUCU.BattleLog.Window");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LogWindow>();
                Log.Info("log window ready");
            }
            catch (Exception e) { _failed = true; Log.Error("could not create the log window", e); }
        }

        const string Pref = "Mods.BattletechUCU.BattleLog.";
        Rect _frac = new Rect(0.005f, 0.50f, 0.30f, 0.26f); // x, y, width, height as fractions of the screen
        bool _loaded, _collapsed, _drag, _resize;
        Vector2 _grab;
        float _scroll;           // px scrolled back from the newest line
        float _total;            // height of every line at the last layout
        int _seenVersion = -1;
        List<Entry> _lines = new List<Entry>();
        GUIStyle _text, _title, _button;
        int _fontSize;

        void Load()
        {
            _loaded = true;
            try
            {
                if (PlayerPrefs.HasKey(Pref + "X"))
                    _frac = new Rect(PlayerPrefs.GetFloat(Pref + "X"), PlayerPrefs.GetFloat(Pref + "Y"), PlayerPrefs.GetFloat(Pref + "W"), PlayerPrefs.GetFloat(Pref + "H"));
                _collapsed = PlayerPrefs.GetInt(Pref + "Collapsed", 0) != 0;
            }
            catch (Exception e) { Log.Error("could not read the window's saved place", e); }
        }

        void Save()
        {
            try
            {
                PlayerPrefs.SetFloat(Pref + "X", _frac.x); PlayerPrefs.SetFloat(Pref + "Y", _frac.y);
                PlayerPrefs.SetFloat(Pref + "W", _frac.width); PlayerPrefs.SetFloat(Pref + "H", _frac.height);
                PlayerPrefs.SetInt(Pref + "Collapsed", _collapsed ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch (Exception e) { Log.Error("could not save the window's place", e); }
        }

        void Styles()
        {
            int size = Mathf.Clamp(Screen.height / 68, 12, 24);
            if (_text != null && size == _fontSize && _text.font == Look.Font) return;
            _fontSize = size;
            _text = new GUIStyle { font = Look.Font, fontSize = size, wordWrap = true, richText = false, alignment = TextAnchor.UpperLeft, normal = { textColor = Look.Text } };
            _title = new GUIStyle(_text) { wordWrap = false, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(size * 0.9f), normal = { textColor = Look.Grey } };
            _button = new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Look.Text } };
        }

        static bool InBattle => UnityGameInstance.BattleTechGame?.Combat != null;

        Rect Pixels()
        {
            float w = Mathf.Clamp(_frac.width * Screen.width, 180, Screen.width), h = Mathf.Clamp(_frac.height * Screen.height, 80, Screen.height);
            float x = Mathf.Clamp(_frac.x * Screen.width, 0, Screen.width - w), y = Mathf.Clamp(_frac.y * Screen.height, 0, Screen.height - h);
            return new Rect(x, y, w, h);
        }

        void Store(Rect r) => _frac = new Rect(r.x / Screen.width, r.y / Screen.height, r.width / Screen.width, r.height / Screen.height);

        void OnGUI()
        {
            try
            {
                if (!InBattle) { _drag = _resize = false; if (Event.current.type == EventType.Repaint) Catch(default(Rect), false); return; }
                if (!_loaded) Load();
                Look.Begin();
                Styles();
                GUI.depth = -50;

                Event e = Event.current;
                Rect r = Pixels();
                float headerH = _fontSize * 1.7f;
                var header = new Rect(r.x, r.y, r.width, headerH);
                var tab = new Rect(r.x, r.y, Mathf.Max(_fontSize * 9f, 150), headerH);
                bool hover = (_collapsed ? tab : r).Contains(e.mousePosition) || _drag || _resize || _barDrag;
                if (e.type == EventType.Repaint) Catch(_collapsed ? tab : r, hover);

                if (_collapsed) { Collapsed(tab, e); return; }

                var button = new Rect(header.xMax - headerH, header.y, headerH, headerH);
                float exportW = _button.CalcSize(new GUIContent("EXPORT")).x + _fontSize;
                var export = new Rect(button.x - exportW - 4, header.y, exportW, headerH);
                var grip = new Rect(r.xMax - headerH * 0.7f, r.yMax - headerH * 0.7f, headerH * 0.7f, headerH * 0.7f);

                // Input: header drags, grip resizes, button collapses, wheel scrolls.
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    if (button.Contains(e.mousePosition)) { _collapsed = true; Save(); e.Use(); return; }
                    if (hover && export.Contains(e.mousePosition)) { Export(); e.Use(); return; }
                    if (grip.Contains(e.mousePosition)) { _resize = true; _grab = new Vector2(r.xMax, r.yMax) - e.mousePosition; e.Use(); }
                    else if (header.Contains(e.mousePosition)) { _drag = true; _grab = e.mousePosition - r.position; e.Use(); }
                }
                else if (e.type == EventType.MouseDrag && (_drag || _resize))
                {
                    if (_drag) { Vector2 to = e.mousePosition - _grab; r.position = to; }
                    else { Vector2 corner = e.mousePosition + _grab; r.width = Mathf.Max(180, corner.x - r.x); r.height = Mathf.Max(80, corner.y - r.y); }
                    Store(r);
                    e.Use();
                }
                else if (e.rawType == EventType.MouseUp && (_drag || _resize)) { _drag = _resize = false; Save(); e.Use(); }
                else if (e.type == EventType.ScrollWheel && hover)
                {
                    _scroll = Mathf.Max(0, _scroll + e.delta.y * _fontSize * 0.8f); // wheel down: older lines
                    e.Use();
                }

                // Frame: solid with a border while moving or resizing; otherwise nothing (transparent) and, on hover, the header.
                bool moving = _drag || _resize;
                if (moving) { Look.Box(r, new Color(Look.Panel.r, Look.Panel.g, Look.Panel.b, 0.92f)); Look.Outline(r, Look.Frame, 2); }
                if (hover)
                {
                    Look.Box(header, new Color(Look.Band.r, Look.Band.g, Look.Band.b, 0.9f));
                    bool notice = _notice != null && Time.realtimeSinceStartup < _noticeUntil;
                    GUI.Label(new Rect(header.x + 8, header.y, export.x - header.x - 12, headerH), notice ? _notice : "BATTLE LOG", _title);
                    Look.Outline(export, Look.Line, 1);
                    GUI.Label(export, "EXPORT", _button);
                    GUI.Label(button, "–", _button);
                    GUI.Label(grip, "◢", _button);
                }

                // Lines: newest at the top, scrolled back by _scroll, fading out toward the bottom.
                var area = new Rect(r.x + 8, r.y + headerH, r.width - 16, r.height - headerH - (hover ? grip.height : 4));
                Lines(area, hover);
            }
            catch (Exception ex)
            {
                _failed = true;
                enabled = false;
                Catch(default(Rect), false);
                Log.Error("the log window failed and is off for this session", ex);
            }
        }

        void Collapsed(Rect tab, Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 0 && tab.Contains(e.mousePosition))
            {
                _drag = true; _grab = e.mousePosition - tab.position; _moved = false; e.Use();
            }
            else if (e.type == EventType.MouseDrag && _drag)
            {
                Rect r = Pixels(); r.position = e.mousePosition - _grab; Store(r); _moved = true; e.Use();
            }
            else if (e.rawType == EventType.MouseUp && _drag)
            {
                _drag = false;
                if (!_moved) _collapsed = false; // a click (no drag) expands it
                Save(); e.Use();
            }
            if (_drag && _moved) { Look.Box(tab, Look.Panel); Look.Outline(tab, Look.Frame, 2); }
            else { Look.Box(tab, new Color(Look.Band.r, Look.Band.g, Look.Band.b, 0.85f)); Look.Outline(tab, Look.Line, 1); }
            GUI.Label(new Rect(tab.x + 8, tab.y, tab.width - 16, tab.height), "BATTLE LOG  +", _title);
        }

        bool _moved;

        // Line heights, cached: only lines added since the last layout are measured, unless the width or font changed.
        float[] _heights = new float[0];
        int _measured;           // how many of _lines have a height in _heights
        Entry _firstMeasured;    // _lines[0] when measured: if it changed, the book dropped old lines and all are measured again
        float _measuredWidth;
        int _measuredFont;
        bool _barDrag;
        float _barGrab;

        void Measure(float width)
        {
            bool fresh = width != _measuredWidth || _fontSize != _measuredFont || _measured > _lines.Count ||
                         (_lines.Count > 0 && !ReferenceEquals(_lines[0], _firstMeasured));
            if (fresh) { _measured = 0; _total = 0; }
            if (_heights.Length < _lines.Count) Array.Resize(ref _heights, Mathf.Max(_lines.Count, _heights.Length * 2));
            var content = new GUIContent();
            float added = 0;
            for (int i = _measured; i < _lines.Count; i++)
            {
                content.text = _lines[i].Text;
                _heights[i] = _text.CalcHeight(content, width);
                added += _heights[i];
            }
            // While scrolled back, new lines don't move the view.
            if (!fresh && _scroll > 0) _scroll += added;
            _total += added;
            _measured = _lines.Count;
            _firstMeasured = _lines.Count > 0 ? _lines[0] : null;
            _measuredWidth = width;
            _measuredFont = _fontSize;
        }

        void Lines(Rect area, bool hover)
        {
            if (LogRules.Book.Version != _seenVersion)
            {
                _seenVersion = LogRules.Book.Version;
                _lines = LogRules.Book.Snapshot();
            }
            if (area.height <= 0 || area.width <= 40) return;

            // The scroll bar (owner, 2026-12-10): always room for it, so the text doesn't re-wrap when you point at the log;
            // drawn while you point at it, or while scrolled back. Drag the thumb, or click the track to page.
            float barW = Mathf.Max(8f, _fontSize * 0.6f);
            var track = new Rect(area.xMax - barW, area.y, barW, area.height);
            var text = new Rect(area.x, area.y, area.width - barW - 6, area.height);
            Measure(text.width);
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _total - text.height));

            var thumbAt = LogRules.Thumb(track.height, text.height, _total, _scroll, _fontSize * 1.5f);
            var thumb = new Rect(track.x, track.y + thumbAt.top, track.width, thumbAt.height);
            Event e = Event.current;
            bool scrollable = _total > text.height;
            if (scrollable && e.type == EventType.MouseDown && e.button == 0 && track.Contains(e.mousePosition))
            {
                if (thumb.Contains(e.mousePosition)) { _barDrag = true; _barGrab = e.mousePosition.y - thumb.y; }
                else _scroll = Mathf.Clamp(_scroll + (e.mousePosition.y > thumb.y ? text.height : -text.height), 0, _total - text.height);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _barDrag)
            {
                _scroll = LogRules.ScrollFor(e.mousePosition.y - _barGrab - track.y, track.height, thumb.height, text.height, _total);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && _barDrag) { _barDrag = false; e.Use(); }

            if (_lines.Count > 0 && e.type == EventType.Repaint)
            {
                // Newest first from the top, scrolled back by _scroll; a line is solid until it nears the bottom, fades over a
                // zone sized from the window height, and is transparent at the bottom edge (LogRules.Fade); nothing is drawn past it.
                var content = new GUIContent();
                float y = -_scroll;
                GUI.BeginGroup(text);
                for (int i = _lines.Count - 1; i >= 0; i--)
                {
                    float h = _heights[i], top = y;
                    y += h;
                    if (y <= 0) continue;                 // above the view (scrolled back past it)
                    if (top >= text.height) break;        // past the bottom: trimmed
                    float alpha = LogRules.Fade(top, h, text.height);
                    if (alpha <= 0.01f) continue;
                    content.text = _lines[i].Text;
                    Color colour = Look.Hex(_lines[i].Colour, Look.Text);
                    var at = new Rect(0, top, text.width, h);
                    // A dark shadow keeps the text readable over the battlefield with no background.
                    _text.normal.textColor = new Color(0, 0, 0, 0.85f * alpha);
                    GUI.Label(new Rect(at.x + 1, at.y + 1, at.width, at.height), content, _text);
                    _text.normal.textColor = new Color(colour.r, colour.g, colour.b, alpha);
                    GUI.Label(at, content, _text);
                }
                GUI.EndGroup();
            }

            if (scrollable && (hover || _scroll > 0 || _barDrag))
            {
                Look.Box(track, new Color(Look.Band.r, Look.Band.g, Look.Band.b, 0.6f));
                Look.Box(thumb, _barDrag ? Look.Text : Look.Frame);
            }
            if (hover && _scroll > 0 && GUI.Button(new Rect(text.xMax - 90, text.y, 90, _fontSize * 1.4f), "NEWEST ▲", _button)) _scroll = 0;
        }

        string _notice;
        float _noticeUntil;

        /// <summary>EXPORT (owner, 2026-12-10): the whole battle's log as a .txt on the player's own desktop (Windows' Desktop
        /// folder, wherever it is redirected, e.g. OneDrive). The header says it was saved; the mod log has the full path.</summary>
        void Export()
        {
            try
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(dir) || !System.IO.Directory.Exists(dir))
                    dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
                DateTime now = DateTime.Now;
                List<Entry> all = LogRules.Book.Snapshot();
                string path = System.IO.Path.Combine(dir, LogRules.ExportFileName(now));
                System.IO.File.WriteAllText(path, LogRules.ExportText(all, now, Main.ModVersion), new System.Text.UTF8Encoding(false));
                _notice = "SAVED TO YOUR DESKTOP";
                Log.Info("exported " + all.Count + " lines to " + path);
            }
            catch (Exception ex) { _notice = "EXPORT FAILED"; Log.Error("could not export the log", ex); }
            _noticeUntil = Time.realtimeSinceStartup + 5f;
        }

        GameObject _catcher;
        RectTransform _catchRect;

        /// <summary>An invisible uGUI image under the window while you point at it: IMGUI doesn't stop clicks reaching the battlefield.</summary>
        void Catch(Rect r, bool on)
        {
            if (_catcher == null && on)
            {
                _catcher = new GameObject("Mods.BattletechUCU.BattleLog.ClickCatcher");
                DontDestroyOnLoad(_catcher);
                Canvas canvas = _catcher.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 31998;
                _catcher.AddComponent<GraphicRaycaster>();
                var img = new GameObject("Area");
                img.transform.SetParent(_catcher.transform, false);
                Image image = img.AddComponent<Image>();
                image.color = new Color(0, 0, 0, 0);
                image.raycastTarget = true;
                _catchRect = image.rectTransform;
                _catchRect.anchorMin = _catchRect.anchorMax = _catchRect.pivot = Vector2.zero;
            }
            if (_catcher == null) return;
            if (_catcher.activeSelf != on) _catcher.SetActive(on);
            if (!on) return;
            _catchRect.anchoredPosition = new Vector2(r.x, Screen.height - r.yMax);
            _catchRect.sizeDelta = new Vector2(r.width, r.height);
        }
    }
}
