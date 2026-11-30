using System;
using System.Collections.Generic;
using System.IO;
using PawArena.LiveEvents;
using PawArena.UI.Events;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PawArena.Editor.UI
{
    /// <summary>Cleans only MainPanel, preserving the user's authored banner and sidebar.</summary>
    public static class StarPassMainPanelCleanup
    {
        private const string CanvasPath = "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string Folder = "Assets/_Project/Prefabs/UI/PawArenaUI/Pass";
        private const string Pending = "Library/PassCleanup.pending";
        private const string Result = "Library/PassCleanup.result";

        [InitializeOnLoadMethod]
        private static void Queue()
        {
            if (File.Exists(Pending))
            {
                EditorApplication.update += RunPending;
            }
        }

        private static void RunPending()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            EditorApplication.update -= RunPending;
            try
            {
                Clean();
                File.WriteAllText(Result, "SUCCESS " + DateTime.UtcNow.ToString("O"));
            }
            catch (Exception exception)
            {
                File.WriteAllText(Result, exception.ToString());
                Debug.LogException(exception);
            }
            finally
            {
                File.Delete(Pending);
            }
        }

        [MenuItem("Paw Arena/UI/Clean Pass MainPanel and Add Examples")]
        public static void Clean()
        {
            var backup = ".codex_staging/star_pass/Canvas.before-main-cleanup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".prefab";
            Directory.CreateDirectory(".codex_staging/star_pass");
            File.Copy(CanvasPath, backup);
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/UI/PawArenaUI", "Pass");
            }
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                Undo.RegisterFullObjectHierarchyUndo(root, "Clean Pass MainPanel");
                var view = root.GetComponentInChildren<EventScreenView>(true);
                var serialized = new SerializedObject(view);
                var banner = Find(root.transform, "EventBanner");
                var sidebar = Find(root.transform, "EventSidebar");
                var protectedObjects = Snapshot(banner, sidebar);
                var panels = serialized.FindProperty("_tabPanels");
                var rewards = ((GameObject)panels.GetArrayElementAtIndex(0).objectReferenceValue).transform;
                var quests = ((GameObject)panels.GetArrayElementAtIndex(1).objectReferenceValue).transform;
                var body = Find(rewards, "RewardsBody");
                var scroll = Get<ScrollRect>(serialized, "_rewardScroll");
                var content = Get<RectTransform>(serialized, "_rewardContent");
                var cardSource = Get<GameObject>(serialized, "_rewardTemplate");
                var weekSource = Get<GameObject>(serialized, "_rewardWeekTemplate");
                var questSource = Get<GameObject>(serialized, "_questTemplate");

                var card = ExportTemplate(cardSource, "PF_PassRewardCard", 250, 518);
                var week = ExportTemplate(weekSource, "PF_PassRewardWeek", 830, 572);
                var quest = ExportTemplate(questSource, "PF_PassQuestRow", 1256, 72);
                serialized.FindProperty("_rewardTemplate").objectReferenceValue = card;
                serialized.FindProperty("_rewardWeekTemplate").objectReferenceValue = week;
                serialized.FindProperty("_questTemplate").objectReferenceValue = quest;
                serialized.FindProperty("_rewardProgress").objectReferenceValue = null;

                // Keep the current body and delete the old scroll, loose template and migration wrapper.
                body.SetParent(rewards, false);
                SetBox((RectTransform)body, 21, 10, 1290, 584);
                for (var i = rewards.childCount - 1; i >= 0; i--)
                {
                    var child = rewards.GetChild(i);
                    if (child != body)
                    {
                        Undo.DestroyObjectImmediate(child.gameObject);
                    }
                }
                if (weekSource != null && !EditorUtility.IsPersistent(weekSource))
                {
                    Undo.DestroyObjectImmediate(weekSource);
                }
                if (questSource != null && !EditorUtility.IsPersistent(questSource))
                {
                    Undo.DestroyObjectImmediate(questSource);
                }
                var oldHardScroll = quests.Find("EventHardQuestScroll");
                if (oldHardScroll != null)
                {
                    Undo.DestroyObjectImmediate(oldHardScroll.gameObject);
                }
                body.gameObject.SetActive(true);
                content.gameObject.SetActive(true);
                content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
                content.anchoredPosition = Vector2.zero;
                content.sizeDelta = new Vector2(0, 572);
                scroll.gameObject.SetActive(true);
                scroll.viewport.gameObject.SetActive(true);
                var bodyLayout = body.GetComponent<HorizontalLayoutGroup>();
                bodyLayout.childAlignment = TextAnchor.MiddleCenter;
                var grand = Get<Image>(serialized, "_grandPrizeIcon").transform.parent.parent;
                grand.gameObject.SetActive(true);
                foreach (var name in new[] { "EventGrandPrizeHeader", "GrandPrizePreview", "EventGrandPrizeTitle", "EventGrandPrizeDescription" })
                {
                    Find(grand, name).gameObject.SetActive(true);
                }
                // Old duplicate price widgets are unused by the StarPass presenter.
                foreach (var field in new[] { "_grandPrizePrice", "_grandPrizePriceIcon", "_grandPrizePremiumAction" })
                {
                    serialized.FindProperty(field).objectReferenceValue = null;
                }
                foreach (var name in new[] { "EventGrandPrizePricePanel", "EventGrandPrizePremiumAction", "EventGrandPrizePrice", "EventGrandPrizePriceIcon" })
                {
                    var obsolete = TryFind(grand, name);
                    if (obsolete != null)
                    {
                        Undo.DestroyObjectImmediate(obsolete.gameObject);
                    }
                }
                serialized.ApplyModifiedProperties();

                foreach (var existing in content.GetComponentsInChildren<StarPassEditorPreview>(true))
                {
                    Undo.DestroyObjectImmediate(existing.gameObject);
                }
                var definition = AssetDatabase.LoadAssetAtPath<LiveEventDefinition>("Assets/_Project/ScriptableObjects/LiveEvents/HalloweenEvent.asset");
                CreateExamples(content, week, card, definition);
                var end = Get<TMP_Text>(serialized, "_rewardEndCountdown").transform.parent;
                end.SetAsLastSibling();
                // Editor preview only; names/prices/icons come from the existing event definition.
                if (definition.Rewards.Count > 0)
                {
                    var prize = definition.Rewards[definition.Rewards.Count - 1];
                    Get<Image>(serialized, "_grandPrizeIcon").sprite = prize.Icon;
                    Get<TMP_Text>(serialized, "_grandPrizeTitle").text = prize.Title;
                    Get<TMP_Text>(serialized, "_grandPrizeDescription").text = prize.Subtitle;
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)body);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                scroll.horizontalNormalizedPosition = 0;
                AssertUnchanged(protectedObjects);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("MainPanel cleaned. Four linked reward examples authored. EventBanner/EventSidebar unchanged. Backup: " + backup);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
        }

        private static GameObject ExportTemplate(GameObject source, string name, float width, float height)
        {
            var path = Folder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var clone = Object.Instantiate(source);
            try
            {
                clone.name = name;
                clone.SetActive(true);
                var rect = (RectTransform)clone.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(width, height);
                rect.localScale = Vector3.one;
                var size = clone.GetComponent<LayoutElement>();
                size.preferredWidth = width;
                size.preferredHeight = height;
                if (name == "PF_PassRewardCard")
                {
                    foreach (var unused in new[] { "RewardStatus", "RewardLockLabel" })
                    {
                        var child = TryFind(clone.transform, unused);
                        if (child != null) Object.DestroyImmediate(child.gameObject);
                    }
                }
                return PrefabUtility.SaveAsPrefabAsset(clone, path);
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        private static void CreateExamples(RectTransform content, GameObject weekPrefab, GameObject cardPrefab, LiveEventDefinition definition)
        {
            var week = (GameObject)PrefabUtility.InstantiatePrefab(weekPrefab, content);
            week.name = "Preview_RewardWeek_EDITOR_ONLY";
            Undo.RegisterCreatedObjectUndo(week, "Add reward examples");
            week.AddComponent<StarPassEditorPreview>();
            week.transform.SetAsFirstSibling();
            var count = Math.Min(4, definition.Rewards.Count - 1);
            var size = week.GetComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = 32 + count * 250 + Math.Max(0, count - 1) * 16;
            Find(week.transform, "RewardWeekHeader").GetComponent<TMP_Text>().text = "Reward examples — Editor only";
            Find(week.transform, "RewardWeekCount").GetComponent<TMP_Text>().text = "1/" + count;
            var items = Find(week.transform, "RewardWeekItems");
            for (var i = 0; i < count; i++)
            {
                var reward = definition.Rewards[i];
                var sample = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, items);
                var owned = i == 0;
                var current = i == 1;
                sample.name = $"Preview_{i + 1:00}_{(owned ? "Owned" : current ? "Current" : "Locked")}_{reward.Title}";
                Find(sample.transform, "RewardTitle").GetComponent<TMP_Text>().text = reward.Title;
                Find(sample.transform, "RewardLevel").GetComponent<TMP_Text>().text = (i + 1).ToString();
                var icon = Find(sample.transform, "RewardIcon").GetComponent<Image>();
                icon.sprite = reward.Icon;
                icon.preserveAspect = true;
                icon.color = i > 1 ? new Color(.55f,.55f,.55f,1) : Color.white;
                Find(sample.transform, "RewardCard").GetComponent<Image>().color = reward.CardColor;
                Find(sample.transform, "RewardOwnedPanel").gameObject.SetActive(owned);
                Find(sample.transform, "RewardOwnedLabel").GetComponent<TMP_Text>().text = "Owned";
                Find(sample.transform, "RewardLockOverlay").gameObject.SetActive(i > 1);
                Find(sample.transform, "RewardCurrentHighlight").gameObject.SetActive(current);
                Find(sample.transform, "RewardEventCurrencyAction").gameObject.SetActive(!owned);
                Find(sample.transform, "RewardPremiumAction").gameObject.SetActive(current);
                Find(sample.transform, "RewardEventCurrencyActionLabel").GetComponent<TMP_Text>().text =
                    reward.EventCurrencyPrice.ToString("N0");
                Find(sample.transform, "RewardPremiumActionLabel").GetComponent<TMP_Text>().text = reward.PremiumPrice.ToString("N0");
                Find(sample.transform, "RewardEventCurrencyIcon").GetComponent<Image>().sprite = definition.CurrencyIcon;
                foreach (var button in sample.GetComponentsInChildren<Button>(true))
                {
                    button.interactable = false;
                }
                foreach (var component in sample.GetComponentsInChildren<Component>(true))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                }
            }
            foreach (var component in week.GetComponentsInChildren<Component>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        }

        private static Dictionary<Object,string> Snapshot(params Transform[] roots)
        {
            var result = new Dictionary<Object,string>();
            foreach (var root in roots)
            {
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component != null) result[component] = EditorJsonUtility.ToJson(component);
                }
            }
            return result;
        }

        private static void AssertUnchanged(Dictionary<Object,string> snapshot)
        {
            foreach (var pair in snapshot)
            {
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                {
                    throw new InvalidOperationException("Protected EventBanner/EventSidebar was modified; Canvas was not saved.");
                }
            }
        }

        private static T Get<T>(SerializedObject owner, string field) where T : Object => (T)owner.FindProperty(field).objectReferenceValue;
        private static Transform Find(Transform root, string name) => TryFind(root, name) ?? throw new InvalidOperationException("Missing " + name);
        private static Transform TryFind(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child;
            }
            return null;
        }
        private static void SetBox(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(width,height);
            rect.localScale = Vector3.one;
        }
    }
}
