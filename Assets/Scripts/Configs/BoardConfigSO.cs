using UnityEngine;

namespace CollapseBlast
{
    // This ScriptableObject keeps the board settings.
    // We use it so we can make different levels easily.
    [CreateAssetMenu(menuName = "CollapseBlast/Board Config", fileName = "BoardConfig")]
    public class BoardConfigSO : ScriptableObject
    {
        [Header("Board Size")]
        [Range(2, 12)] public int rows = 8;
        [Range(2, 12)] public int cols = 8;

        [Header("Colors")]
        [Range(1, 6)] public int colorCount = 5;

        [Header("Group Icon Thresholds (A < B < C)")]
        [Tooltip("If group size is <= A => default icon")]
        [Min(0)] public int A = 4;

        [Tooltip("If group size is > A and <= B => first icon")]
        [Min(0)] public int B = 7;

        [Tooltip("If group size is > B and <= C => second icon. If > C => third icon")]
        [Min(0)] public int C = 9;

        [Header("Boxes")]
        [Tooltip("Chance to spawn a Box obstacle on initial fill (0..1). You can set 0 while testing.")]
        [Range(0f, 1f)] public float boxChance = 0.08f;

        [Header("Random (Optional)")]
        public bool useSeed = false;
        public int seed = 12345;

        [Header("Visual/Grid")]
        [Tooltip("World units per cell (only for view placement).")]
        public float cellSize = 1f;

        // Make values safe (so we don't break the game by mistake)
        public void Validate()
        {
            rows = Mathf.Clamp(rows, 2, 12);
            cols = Mathf.Clamp(cols, 2, 12);
            colorCount = Mathf.Clamp(colorCount, 1, 6);

            // Keep thresholds in order
            if (B < A)
            {
                B = A;
            }

            if (C < B)
            {
                C = B;
            }
        }

        // This converts group size to icon tier.
        public IconTier GetTier(int groupSize)
        {
            if (groupSize <= A)
            {
                return IconTier.Default;
            }

            if (groupSize <= B)
            {
                return IconTier.First;
            }

            if (groupSize <= C)
            {
                return IconTier.Second;
            }

            return IconTier.Third;
        }
    }

    public enum IconTier : byte
    {
        Default = 0,
        First = 1,
        Second = 2,
        Third = 3
    }
}
