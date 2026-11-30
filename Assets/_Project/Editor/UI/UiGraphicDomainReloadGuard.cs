using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Prevents Unity 6000.4 Inspector styles from being initialized without a GUI skin
    /// while the Inspector rebuilds its preview after a script compilation.
    /// </summary>
    [InitializeOnLoad]
    public static class UiGraphicDomainReloadGuard
    {
        private const string SelectionIdsKey =
            "PawArena.UiGraphicDomainReloadGuard.SelectionIds";
        private const string RestorePendingKey =
            "PawArena.UiGraphicDomainReloadGuard.RestorePending";
        private const string LegacyInspectorRestorePendingKey =
            "PawArena.UiGraphicDomainReloadGuard.InspectorRestorePending";
        private const int SafeUpdateCount = 16;
        private const int MinimumSelectableCapacity = 10;

        private const BindingFlags SelectableInstanceFieldFlags =
            BindingFlags.Instance | BindingFlags.NonPublic;

        private const BindingFlags SelectableStaticFieldFlags =
            BindingFlags.Static | BindingFlags.NonPublic;

        private static int _remainingSafeUpdates;
        static UiGraphicDomainReloadGuard()
        {
            CompilationPipeline.compilationStarted -= HandleCompilationStarted;
            CompilationPipeline.compilationStarted += HandleCompilationStarted;
            AssemblyReloadEvents.beforeAssemblyReload -= PrepareSelectionForReload;
            AssemblyReloadEvents.beforeAssemblyReload += PrepareSelectionForReload;

            ResetSelectableRegistryAfterDomainReload();
            RestoreLegacyClosedInspector();

            // Never change Selection from an InitializeOnLoad constructor. Unity is
            // still restoring the editor domain here and EditorStyles has no active
            // GUI skin yet. Forcing an Inspector redraw at this point poisons
            // PropertyEditor.Styles for the rest of the domain.
            ScheduleSelectionRestore();
        }

        private static void RestoreLegacyClosedInspector()
        {
            if (Application.isBatchMode ||
                !SessionState.GetBool(LegacyInspectorRestorePendingKey, false))
            {
                return;
            }

            SessionState.EraseBool(LegacyInspectorRestorePendingKey);
            EditorApplication.delayCall += OpenInspectorIfMissing;
        }

        private static void OpenInspectorIfMissing()
        {
            var inspectorType =
                typeof(EditorWindow).Assembly.GetType("UnityEditor.InspectorWindow");
            if (inspectorType != null &&
                Resources.FindObjectsOfTypeAll(inspectorType).Length == 0)
            {
                EditorWindow.GetWindow(inspectorType);
            }
        }

        /// <summary>
        /// Re-synchronizes uGUI's static Selectable registry before Unity restores
        /// scene lifecycle callbacks after a domain reload.
        /// </summary>
        private static void ResetSelectableRegistryAfterDomainReload()
        {
            var selectableType = typeof(Selectable);
            var selectablesField = selectableType.GetField(
                "s_Selectables",
                SelectableStaticFieldFlags);
            var selectableCountField = selectableType.GetField(
                "s_SelectableCount",
                SelectableStaticFieldFlags);
            var enableCalledField = selectableType.GetField(
                "m_EnableCalled",
                SelectableInstanceFieldFlags);
            var currentIndexField = selectableType.GetField(
                "m_CurrentIndex",
                SelectableInstanceFieldFlags);

            if (selectablesField == null ||
                selectableCountField == null ||
                enableCalledField == null ||
                currentIndexField == null)
            {
                Debug.LogWarning(
                    $"{nameof(UiGraphicDomainReloadGuard)} could not reset the " +
                    "uGUI Selectable registry because its internal fields changed.");
                return;
            }

            var selectables = Resources.FindObjectsOfTypeAll<Selectable>();
            var capacity = Mathf.Max(MinimumSelectableCapacity, selectables.Length);
            selectablesField.SetValue(null, new Selectable[capacity]);
            selectableCountField.SetValue(null, 0);

            for (var index = 0; index < selectables.Length; index++)
            {
                var selectable = selectables[index];
                if (selectable == null)
                {
                    continue;
                }

                enableCalledField.SetValue(selectable, false);
                currentIndexField.SetValue(selectable, -1);
            }
        }

        private static void HandleCompilationStarted(object context)
        {
            PrepareSelectionForReload();
        }

        private static void PrepareSelectionForReload()
        {
            if (Application.isBatchMode ||
                SessionState.GetBool(RestorePendingKey, false))
            {
                return;
            }

            // Preserve docked Inspector windows and their tabs. Closing an Inspector
            // during compilation permanently removes that tab from the user's layout.
            SessionState.SetBool(RestorePendingKey, true);

            var selectionIds = Selection.entityIds;
            if (selectionIds.Length == 0)
            {
                return;
            }

            SessionState.SetString(
                SelectionIdsKey,
                string.Join(",", selectionIds.Select(id =>
                    EntityId.ToULong(id).ToString(CultureInfo.InvariantCulture))));
            Selection.objects = Array.Empty<Object>();
        }

        private static void ScheduleSelectionRestore()
        {
            if (Application.isBatchMode ||
                !SessionState.GetBool(RestorePendingKey, false))
            {
                return;
            }

            _remainingSafeUpdates = SafeUpdateCount;
            EditorApplication.update -= TryRestoreSelection;
            EditorApplication.update += TryRestoreSelection;
        }

        private static void TryRestoreSelection()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                _remainingSafeUpdates = SafeUpdateCount;
                return;
            }

            if (_remainingSafeUpdates-- > 0)
            {
                return;
            }

            EditorApplication.update -= TryRestoreSelection;

            var serializedIds = SessionState.GetString(SelectionIdsKey, string.Empty);
            SessionState.EraseString(SelectionIdsKey);
            SessionState.EraseBool(RestorePendingKey);

            // Respect a selection the user made while Unity was compiling.
            if (Selection.objects.Length != 0 || string.IsNullOrWhiteSpace(serializedIds))
            {
                return;
            }

            var restoredObjects = serializedIds
                .Split(',')
                .Select(ParseEntityId)
                .Where(id => id != EntityId.None)
                .Select(EditorUtility.EntityIdToObject)
                .Where(instance => instance != null)
                .ToArray();

            if (restoredObjects.Length > 0)
            {
                Selection.objects = restoredObjects;
            }
        }

        private static EntityId ParseEntityId(string serializedId)
        {
            return ulong.TryParse(
                serializedId,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var rawEntityId)
                ? EntityId.FromULong(rawEntityId)
                : EntityId.None;
        }
    }
}
