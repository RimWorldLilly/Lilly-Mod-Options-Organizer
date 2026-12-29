using System;
using UnityEngine;
using Verse;

namespace Lilly.ModOptionsOrganizer
{
    internal sealed class OrganizerTextInputWindow : Window
    {
        private readonly string title;
        private readonly Action<string> onAccept;
        private const string InputControlName = "LillyModOptionsOrganizerTextInput";
        private bool focusInputOnOpen = true;
        private string value;

        public override Vector2 InitialSize => new Vector2(440f, 150f);

        public OrganizerTextInputWindow(string title, string initialValue, Action<string> onAccept)
        {
            this.title = title ?? string.Empty;
            value = initialValue ?? string.Empty;
            this.onAccept = onAccept;
            forcePause = false;
            doCloseX = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = true;
            draggable = true;
        }

        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, rect.width, 30f), title);
            Text.Font = GameFont.Small;
            Event current = Event.current;
            bool enterPressed = current.type == EventType.KeyDown
                && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter)
                && string.IsNullOrEmpty(UnityEngine.Input.compositionString);
            GUI.SetNextControlName(InputControlName);
            value = Widgets.TextField(new Rect(0f, 38f, rect.width, 32f), value);
            if (focusInputOnOpen && current.type == EventType.Repaint)
            {
                GUI.FocusControl(InputControlName);
                focusInputOnOpen = false;
            }
            if (enterPressed)
            {
                current.Use();
                Accept();
                return;
            }

            const float width = 100f;
            float y = rect.height - 34f;
            if (Widgets.ButtonText(new Rect(rect.width - width * 2f - 8f, y, width, 30f),
                "LillyModOptionsOrganizer_Cancel".Translate()))
            {
                Close();
                return;
            }
            if (Widgets.ButtonText(new Rect(rect.width - width, y, width, 30f),
                "LillyModOptionsOrganizer_Confirm".Translate()))
                Accept();
        }

        private void Accept()
        {
            string accepted = value == null ? string.Empty : value.Trim();
            if (accepted.Length == 0)
            {
                Messages.Message("LillyModOptionsOrganizer_EmptyName".Translate(),
                    RimWorld.MessageTypeDefOf.RejectInput, false);
                return;
            }

            onAccept?.Invoke(accepted);
            Close();
        }
    }
}