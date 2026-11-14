using System;
using System.Collections.Generic;
using Jotunn.GUI;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Blot
{
    // uGUI building blocks that copy the game's own inventory look at runtime (owner request
    // 2026-10-02: "the same inventory graphic design ... same font styles and size"):
    //   panel  - the background Image of the inventory's container panel (sprite, material,
    //            tint), else Jotunn's wood panel;
    //   header - the container title's TMP style (InventoryGui.m_containerName);
    //   body   - the recipe description's TMP style (InventoryGui.m_recipeDecription);
    //   small  - the weight label's style (InventoryGui.m_weight);
    //   button - a copy of the container's "Take all" button.
    internal static class UiKit
    {
        private static InventoryGui Inv => InventoryGui.instance;
        private static bool _loggedPanel;

        public static bool Ready => Inv != null && GUIManager.Instance != null && GUIManager.CustomGUIFront != null;

        public static GameObject Panel(string name, float width, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(GUIManager.CustomGUIFront.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(width, 200f);

            var img = go.AddComponent<Image>();
            var src = PanelImage();
            if (src != null)
            {
                img.sprite = src.sprite;
                img.type = src.type;
                img.material = src.material;
                img.color = src.color;
                img.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
                img.fillCenter = src.fillCenter;
            }
            else
            {
                GUIManager.Instance.ApplyWoodpanelStyle(go.transform);
            }

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(26, 26, 22, 22);
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            try { go.AddComponent<DragWindowCntrl>(); } catch { }
            return go;
        }

        // The inventory's wood panel. v0.2.1 took "the largest image" and got 'darken_blob' - a
        // nearly transparent shadow behind the panel. Now: only opaque WOOD-PANEL sprites,
        // preferring the container (chest) panel, then the player panel, then anything in the
        // inventory; else Jotunn's copy of the game's wood panel.
        private static Image PanelImage()
        {
            if (Inv == null) return null;
            Image best = null;
            var seen = new List<string>();
            foreach (var root in new Transform[] { Inv.m_container, Inv.m_player, Inv.transform })
            {
                if (root == null) continue;
                float bestArea = 0f;
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite == null) continue;
                    var n = img.sprite.name.ToLowerInvariant();
                    if (seen.Count < 40 && !seen.Contains(n)) seen.Add(n);
                    // v0.2.2 took 'woodpanel_container_mask' - a flat mask shape the game tints
                    // (it came out yellow). Masks are skipped; the chest's own
                    // 'woodpanel_container' wins outright.
                    if (!n.Contains("woodpanel") || n.Contains("mask") || img.color.a < 0.5f) continue;
                    var r = img.rectTransform.rect;
                    float area = Mathf.Abs(r.width * r.height) + (n == "woodpanel_container" ? 1e9f : 0f);
                    if (best == null || area > bestArea) { best = img; bestArea = area; }
                }
                if (best != null) break;
            }
            if (!_loggedPanel)
            {
                _loggedPanel = true;
                BlotPlugin.Log.LogInfo(best != null
                    ? $"Blot panels copy the inventory background '{best.sprite.name}' ({best.type}, alpha {best.color.a:0.##}); text styles from InventoryGui (title font '{Inv.m_containerName?.font?.name}', size {Inv.m_containerName?.fontSize})."
                    : "No wood panel in the inventory - Blot panels use Jotunn's copy of the game's wood panel.");
                BlotPlugin.Log.LogInfo("Inventory sprites seen: " + string.Join(", ", seen));
            }
            return best;
        }

        public static TMP_Text Header(Transform parent, string text) => Text(parent, text, Inv != null ? Inv.m_containerName : null, 1f);
        public static TMP_Text Body(Transform parent, string text) => Text(parent, text, Inv != null ? (Inv.m_recipeDecription ?? Inv.m_weight) : null, 1f);
        public static TMP_Text Small(Transform parent, string text) => Text(parent, text, Inv != null ? (Inv.m_weight ?? Inv.m_recipeDecription) : null, 1f);

        private static TMP_Text Text(Transform parent, string text, TMP_Text style, float scale)
        {
            var go = new GameObject("text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (style != null)
            {
                t.font = style.font;
                t.fontSharedMaterial = style.fontSharedMaterial;
                t.fontSize = style.fontSize * scale;
                t.color = style.color;
                t.fontStyle = style.fontStyle;
                t.characterSpacing = style.characterSpacing;
            }
            else
            {
                t.fontSize = 18f;
                t.color = GUIManager.Instance.ValheimBeige;
            }
            t.enableAutoSizing = false;
            t.richText = true;
            t.enableWordWrapping = true;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.raycastTarget = false;
            t.text = text ?? "";
            return t;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, bool interactable = true, float width = 0f)
        {
            GameObject go;
            var src = Inv != null ? Inv.m_takeAllButton : null;
            if (src != null)
            {
                go = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
                go.name = "button";
                var pad = go.GetComponent<UIGamePad>();
                if (pad != null) UnityEngine.Object.Destroy(pad);
                foreach (var hint in go.GetComponentsInChildren<UIGamePad>(true)) UnityEngine.Object.Destroy(hint);
                go.SetActive(true);
            }
            else
            {
                go = GUIManager.Instance.CreateButton(label, parent, Vector2.zero, Vector2.zero, Vector2.zero, 160f, 32f);
            }
            var b = go.GetComponent<Button>();
            b.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            if (onClick != null) b.onClick.AddListener(onClick);
            b.interactable = interactable;
            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = label;
            else { var legacy = go.GetComponentInChildren<Text>(true); if (legacy != null) legacy.text = label; }

            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            float h = src != null ? Mathf.Max(28f, ((RectTransform)src.transform).rect.height) : 32f;
            le.minHeight = le.preferredHeight = h;
            if (width > 0f) { le.minWidth = le.preferredWidth = width; le.flexibleWidth = 0f; }
            return b;
        }

        public static Transform Row(Transform parent, float spacing = 8f)
        {
            var go = new GameObject("row", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return go.transform;
        }

        public static void Grow(Component c)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
        }

        public static void Space(Transform parent, float h)
        {
            var go = new GameObject("space", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = h;
        }

        public static void Clear(GameObject panel)
        {
            if (panel == null) return;
            for (int i = panel.transform.childCount - 1; i >= 0; i--)
            {
                var c = panel.transform.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        public static string Orange(string s) => $"<color=#FFA500>{s}</color>";
        public static string Grey(string s) => $"<color=#A0A0A0>{s}</color>";
    }
}
