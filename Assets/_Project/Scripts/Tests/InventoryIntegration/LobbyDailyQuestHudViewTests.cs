using NUnit.Framework;
using PawArena.Core.Quests;
using PawArena.UI.Hud;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Tests.Inventory
{
    /// <summary>Verifies the interactive Daily Quest fallback and claimed-row rotation.</summary>
    public sealed class LobbyDailyQuestHudViewTests
    {
        [Test]
        public void Initialize_BuildsOneInteractivePanelAndKeepsInviteOutsideFriendRow()
        {
            var canvasObject = new GameObject("PawArenaCanvas", typeof(RectTransform), typeof(Canvas));
            var systems = new GameObject("DailyQuestSystems");

            try
            {
                var canvas = canvasObject.GetComponent<Canvas>();
                var referenceText = new GameObject("ReferenceText", typeof(RectTransform), typeof(TextMeshProUGUI));
                referenceText.transform.SetParent(canvasObject.transform, false);
                var view = systems.AddComponent<LobbyDailyQuestHudView>();
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_parentCanvas").objectReferenceValue = canvas;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var requested = DailyQuestId.PlayWithFriend;
                var questRequestCount = 0;
                var inviteRequestCount = 0;
                view.QuestRequested += id =>
                {
                    requested = id;
                    questRequestCount++;
                };
                view.InviteRequested += () => inviteRequestCount++;

                Assert.That(view.Initialize(), Is.True);
                Assert.That(view.Initialize(), Is.True);
                var root = canvasObject.transform.Find("DailyQuestHud");
                var playRow = root.Find("QuestRow_0");
                var friendRow = root.Find("QuestRow_2");
                var invite = root.Find("FriendQuestInviteButton") as RectTransform;

                playRow.GetComponent<Button>().onClick.Invoke();
                invite.GetComponent<Button>().onClick.Invoke();

                Assert.That(questRequestCount, Is.EqualTo(1));
                Assert.That(requested, Is.EqualTo(DailyQuestId.PlayMatches));
                Assert.That(inviteRequestCount, Is.EqualTo(1));
                view.SetSlot(0, new DailyQuestProgress(DailyQuestId.Knockouts, 2, 3, 100, false));
                playRow.GetComponent<Button>().onClick.Invoke();
                Assert.That(requested, Is.EqualTo(DailyQuestId.Knockouts));
                Assert.That(invite.parent, Is.SameAs(root));
                Assert.That(friendRow.Find("FriendQuestInviteButton"), Is.Null);
                AssertInviteIsOutsideAndAligned((RectTransform)root, (RectTransform)friendRow, invite);
                Assert.That(canvasObject.transform.Find("DailyFriendQuestHud"), Is.Null);

                view.SetVisible(false);
                Assert.That(root.gameObject.activeSelf, Is.False);
                Assert.That(invite.gameObject.activeInHierarchy, Is.False);
                view.SetVisible(true);
                Assert.That(root.gameObject.activeSelf, Is.True);
                Assert.That(invite.gameObject.activeInHierarchy, Is.True);

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayMatches, 5, 5, 50, false));
                Assert.That(playRow.Find("QuestText_0").GetComponent<TMP_Text>().text,
                    Is.EqualTo("Claim!"));
                Assert.That(playRow.GetComponent<Button>().interactable, Is.True);

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayMatches, 5, 5, 50, true));
                Assert.That(playRow.gameObject.activeSelf, Is.False);

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayWithFriend, 3, 3, 150, true));
                view.SetVisible(false);
                view.SetVisible(true);
                Assert.That(invite.gameObject.activeInHierarchy, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(systems);
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void SetQuestProgress_ClaimedQuestHidesAndRemainingQuestsMoveUp()
        {
            var canvasObject = new GameObject("PawArenaCanvas", typeof(RectTransform), typeof(Canvas));
            var systems = new GameObject("DailyQuestSystems");

            try
            {
                var canvas = canvasObject.GetComponent<Canvas>();
                var referenceText = new GameObject("ReferenceText", typeof(RectTransform), typeof(TextMeshProUGUI));
                referenceText.transform.SetParent(canvasObject.transform, false);
                var view = systems.AddComponent<LobbyDailyQuestHudView>();
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_parentCanvas").objectReferenceValue = canvas;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(view.Initialize(), Is.True);
                var root = canvasObject.transform.Find("DailyQuestHud");
                var playRow = (RectTransform)root.Find("QuestRow_0");
                var winRow = (RectTransform)root.Find("QuestRow_1");
                var friendRow = (RectTransform)root.Find("QuestRow_2");
                var invite = root.Find("FriendQuestInviteButton") as RectTransform;
                var firstSlot = playRow.anchoredPosition;
                var secondSlot = winRow.anchoredPosition;
                var thirdSlot = friendRow.anchoredPosition;

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayMatches, 0, 5, 50, false));
                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.WinMatches, 1, 1, 75, false));
                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayWithFriend, 0, 3, 150, false));

                Assert.That(winRow.gameObject.activeSelf, Is.True);
                Assert.That(winRow.anchoredPosition, Is.EqualTo(secondSlot));

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.WinMatches, 1, 1, 75, true));

                Assert.That(winRow.gameObject.activeSelf, Is.False);
                Assert.That(playRow.anchoredPosition, Is.EqualTo(firstSlot));
                Assert.That(friendRow.anchoredPosition, Is.EqualTo(secondSlot));
                AssertInviteIsOutsideAndAligned((RectTransform)root, friendRow, invite);

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayMatches, 5, 5, 50, true));

                Assert.That(playRow.gameObject.activeSelf, Is.False);
                Assert.That(friendRow.anchoredPosition, Is.EqualTo(firstSlot));

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayWithFriend, 3, 3, 150, true));

                Assert.That(friendRow.gameObject.activeSelf, Is.False);
                Assert.That(invite.gameObject.activeInHierarchy, Is.False);

                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayMatches, 0, 5, 50, false));
                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.WinMatches, 0, 1, 75, false));
                view.SetQuestProgress(new DailyQuestProgress(
                    DailyQuestId.PlayWithFriend, 0, 3, 150, false));

                Assert.That(playRow.gameObject.activeSelf, Is.True);
                Assert.That(winRow.gameObject.activeSelf, Is.True);
                Assert.That(friendRow.gameObject.activeSelf, Is.True);
                Assert.That(playRow.anchoredPosition, Is.EqualTo(firstSlot));
                Assert.That(winRow.anchoredPosition, Is.EqualTo(secondSlot));
                Assert.That(friendRow.anchoredPosition, Is.EqualTo(thirdSlot));
                Assert.That(invite.gameObject.activeInHierarchy, Is.True);
                AssertInviteIsOutsideAndAligned((RectTransform)root, friendRow, invite);
            }
            finally
            {
                Object.DestroyImmediate(systems);
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void Initialize_AuthoredPanelMovesLegacyInviteOutsideWithoutDuplicatingIt()
        {
            var canvasObject = new GameObject("PawArenaCanvas", typeof(RectTransform), typeof(Canvas));
            var systems = new GameObject("DailyQuestSystems");

            try
            {
                var canvas = canvasObject.GetComponent<Canvas>();
                var root = BuildAuthoredQuestPanel(canvasObject.transform);
                var friendRow = root.Find("QuestRow_2") as RectTransform;
                var legacyInvite = BuildInviteButton(friendRow);
                var view = systems.AddComponent<LobbyDailyQuestHudView>();
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_parentCanvas").objectReferenceValue = canvas;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var inviteRequestCount = 0;
                view.InviteRequested += () => inviteRequestCount++;

                Assert.That(view.Initialize(), Is.True);
                var invite = root.Find("FriendQuestInviteButton") as RectTransform;
                invite.GetComponent<Button>().onClick.Invoke();

                Assert.That(invite, Is.SameAs(legacyInvite));
                Assert.That(inviteRequestCount, Is.EqualTo(1));
                AssertInviteIsOutsideAndAligned(root, friendRow, invite);
                Assert.That(CountNamedDescendants(canvasObject.transform, "FriendQuestInviteButton"), Is.EqualTo(1));

                view.SetVisible(false);
                Assert.That(root.gameObject.activeSelf, Is.False);
                Assert.That(invite.gameObject.activeInHierarchy, Is.False);
                view.SetVisible(true);
                Assert.That(root.gameObject.activeSelf, Is.True);
                Assert.That(invite.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(systems);
                Object.DestroyImmediate(canvasObject);
            }
        }

        private static RectTransform BuildAuthoredQuestPanel(Transform parent)
        {
            var rootObject = new GameObject("HUD_Quests", typeof(RectTransform), typeof(Image));
            rootObject.transform.SetParent(parent, false);
            var root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(1f, 0.7f);
            root.anchorMax = new Vector2(1f, 0.7f);
            root.sizeDelta = new Vector2(355f, 230f);
            root.anchoredPosition = new Vector2(-207f, 0f);

            for (var index = 0; index < 3; index++)
            {
                var rowObject = new GameObject($"QuestRow_{index}", typeof(RectTransform), typeof(Image));
                rowObject.transform.SetParent(root, false);
                var row = rowObject.GetComponent<RectTransform>();
                row.anchorMin = new Vector2(0.5f, 0.5f);
                row.anchorMax = new Vector2(0.5f, 0.5f);
                row.sizeDelta = new Vector2(320f, 48f);
                row.anchoredPosition = new Vector2(0f, 44f - index * 52f);

                var textObject = new GameObject($"QuestText_{index}", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(row, false);
                new GameObject($"QuestProgress_{index}", typeof(RectTransform), typeof(TextMeshProUGUI))
                    .transform.SetParent(row, false);
                var reward = new GameObject($"QuestRewardGroup_{index}", typeof(RectTransform));
                reward.transform.SetParent(row, false);
                new GameObject($"QuestReward_{index}", typeof(RectTransform), typeof(TextMeshProUGUI))
                    .transform.SetParent(reward.transform, false);
            }

            var timerObject = new GameObject("QuestTimer", typeof(RectTransform), typeof(TextMeshProUGUI));
            timerObject.transform.SetParent(root, false);
            return root;
        }

        private static RectTransform BuildInviteButton(Transform parent)
        {
            var inviteObject = new GameObject(
                "FriendQuestInviteButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            inviteObject.transform.SetParent(parent, false);
            return inviteObject.GetComponent<RectTransform>();
        }

        private static void AssertInviteIsOutsideAndAligned(
            RectTransform root,
            RectTransform friendRow,
            RectTransform invite)
        {
            var rowLeft = friendRow.TransformPoint(new Vector3(friendRow.rect.xMin, 0f, 0f)).x;
            var inviteRight = invite.TransformPoint(new Vector3(invite.rect.xMax, 0f, 0f)).x;
            var friendCenter = friendRow.TransformPoint(friendRow.rect.center).y;
            var inviteCenter = invite.TransformPoint(invite.rect.center).y;

            Assert.That(inviteRight, Is.LessThan(rowLeft));
            Assert.That(inviteCenter, Is.EqualTo(friendCenter).Within(0.01f));
        }

        private static int CountNamedDescendants(Transform root, string objectName)
        {
            var count = 0;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (transforms[index].name == objectName)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
