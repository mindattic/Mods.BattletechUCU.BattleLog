using System;
using System.Collections.Generic;
using BattleTech;
using UnityEngine;

using Mods.BattletechUCU.Shared;

using Look = Mods.BattletechUCU.Shared.GameLook;

namespace Mods.BattletechUCU.BattleLog.Patches
{
    /// <summary>
    /// The log window (owner's design, 2026-12-10). It is a Shared FloatingPanel, the same panel as the co-op PARTY list
    /// (owner, 2026-12-11: one base code for drawing, dragging and collapsing): it starts at the lower left; the mouse away
    /// it is transparent and only the lines show; pointed at, a white outline and a header with BATTLE LOG, the
    /// corner button and the collapse button; drag the header to move it (it stays where it is dropped; near a corner it snaps into it), drag
    /// the corner grip to resize it, collapse it to a "BATTLE LOG  +" tab (click the tab to expand it again). Hover and use
    /// the mouse wheel to scroll back; the newest line is added at the top and pushes older ones down, which fade out as
    /// they reach the bottom edge (LogRules.Fade, sized from the window height). Place, size and collapse are kept in Unity
    /// PlayerPrefs (the same keys as before, so a window the player placed stays put). Only in battle.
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

        // Lower left, 30% by 26% of the screen until the player moves it.
        readonly FloatingPanel _panel = new FloatingPanel("Mods.BattletechUCU.BattleLog", "BATTLE LOG", new Vector2(0.005f, 0.50f), new Vector2(0.30f, 0.26f));
        float _scroll;           // px scrolled back from the newest line
        float _total;            // height of every line at the last layout
        int _seenVersion = -1;
        List<Entry> _lines = new List<Entry>();
        GUIStyle _text, _title, _button;
        int _fontSize;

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

        void OnGUI()
        {
            try
            {
                if (!InBattle) { _barDrag = false; _panel.Hide(); return; }
                Look.Begin();
                Styles();
                GUI.depth = -50;

                // The panel draws the frame and header and handles moving, resizing, the corner button and collapsing.
                Rect? drawn = _panel.Draw(Vector2.zero, _fontSize);
                if (drawn == null) { _barDrag = false; return; }
                Rect content = drawn.Value;
                Event e = Event.current;
                bool hover = _panel.Hover || _barDrag;

                if (e.type == EventType.ScrollWheel && hover)
                {
                    _scroll = Mathf.Max(0, _scroll + e.delta.y * _fontSize * 0.8f); // wheel down: older lines
                    e.Use();
                }

                // Lines: newest at the top, scrolled back by _scroll, fading out toward the bottom; clear of the resize grip on hover.
                float grip = _panel.HeaderHeight * 0.7f;
                var area = new Rect(content.x + 8, content.y, content.width - 16, content.height - (_panel.Hover ? grip : 4));
                Lines(area, hover);
            }
            catch (Exception ex)
            {
                _failed = true;
                enabled = false;
                _panel.Off();
                Log.Error("the log window failed and is off for this session", ex);
            }
        }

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
    }
}
