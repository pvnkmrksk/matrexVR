using System;

namespace ConfigurationUI
{
    /// <summary>
    /// Pure, host-testable step selection math across sequence add, replace, duplicate,
    /// remove, and reorder mutations so UI selection never falls out of bounds.
    /// </summary>
    public static class ProtocolSelectionModel
    {
        public static int Clamp(int index, int stepCount)
        {
            if (stepCount <= 0) return 0;
            if (index < 0) return 0;
            if (index >= stepCount) return stepCount - 1;
            return index;
        }

        public static bool TryResolveActiveStep(int index, int stepCount, out int resolvedIndex)
        {
            if (stepCount <= 0)
            {
                resolvedIndex = -1;
                return false;
            }
            resolvedIndex = Clamp(index, stepCount);
            return true;
        }

        public static int SelectAfterAppend(int newStepCount) =>
            Math.Max(0, newStepCount - 1);

        public static int SelectAfterReplace(int replacedIndex, int newStepCount) =>
            Clamp(replacedIndex, newStepCount);

        public static int SelectAfterDuplicate(int duplicatedSourceIndex, int countBeforeDuplicate) =>
            Clamp(duplicatedSourceIndex + 1, countBeforeDuplicate + 1);

        /// <summary>
        /// Selects the immediate surviving neighbor at the removed slot (matching MATREX sequence builder behavior),
        /// remaining safely bounded at 0 when the final step is removed.
        /// </summary>
        public static int SelectAfterRemove(int removedIndex, int countBeforeRemove) =>
            Math.Max(0, Math.Min(removedIndex, countBeforeRemove - 2));

        /// <summary>Tracks a previously selected step across a drag/arrow reorder from <paramref name="fromIndex"/> to <paramref name="toIndex"/>.</summary>
        public static int SelectAfterReorder(int fromIndex, int toIndex, int activeIndex, int stepCount)
        {
            if (stepCount <= 0) return 0;
            if (activeIndex == fromIndex) return Clamp(toIndex, stepCount);
            if (fromIndex < activeIndex && toIndex >= activeIndex) return Clamp(activeIndex - 1, stepCount);
            if (fromIndex > activeIndex && toIndex <= activeIndex) return Clamp(activeIndex + 1, stepCount);
            return Clamp(activeIndex, stepCount);
        }
    }
}
