using UnityEngine;

namespace CollapseBlast
{
    [CreateAssetMenu(menuName = "CollapseBlast/Sprite Set", fileName = "SpriteSet")]
    public class SpriteSetSO : ScriptableObject
    {
        public const int MaxColors = 6;

        [System.Serializable]
        public struct ColorSprites
        {
            public Sprite defaultIcon;
            public Sprite firstIcon;
            public Sprite secondIcon;
            public Sprite thirdIcon;
        }

        [Header("Per-Color Sprites (size should be 6)")]
        public ColorSprites[] colors = new ColorSprites[MaxColors];

        [Header("Box Obstacle Sprites")]
        public Sprite boxHp2;
        public Sprite boxHp1;

        // pick correct sprite by color and tier
        public Sprite GetColorSprite(int colorIndex, IconTier tier, int k)
        {
            // basic checks
            if (colorIndex < 0)
            {
                return null;
            }

            if (colorIndex >= k)
            {
                return null;
            }

            if (colors == null)
            {
                return null;
            }

            if (colors.Length < k)
            {
                return null;
            }

            ColorSprites pack = colors[colorIndex];

            // choose sprite by tier and if that tier sprite is missing, use default
            if (tier == IconTier.Default)
            {
                return pack.defaultIcon;
            }
            else if (tier == IconTier.First)
            {
                if (pack.firstIcon != null)
                {
                    return pack.firstIcon;
                }
                else
                {
                    return pack.defaultIcon;
                }
            }
            else if (tier == IconTier.Second)
            {
                if (pack.secondIcon != null)
                {
                    return pack.secondIcon;
                }
                else
                {
                    return pack.defaultIcon;
                }
            }
            else if (tier == IconTier.Third)
            {
                if (pack.thirdIcon != null)
                {
                    return pack.thirdIcon;
                }
                else
                {
                    return pack.defaultIcon;
                }
            }

            return pack.defaultIcon;
        }

        // hp is 2 or 1 for boxes
        public Sprite GetBoxSprite(int hp)
        {
            if (hp == 2)
            {
                return boxHp2;
            }
            else if (hp == 1)
            {
                return boxHp1;
            }

            return boxHp1;
        }

        // keep array always 6 in editor
        void OnValidate()
        {
            if (colors == null || colors.Length != MaxColors)
            {
                ColorSprites[] newArr = new ColorSprites[MaxColors];

                if (colors != null)
                {
                    int copyCount = Mathf.Min(colors.Length, MaxColors);

                    for (int i = 0; i < copyCount; i++)
                    {
                        newArr[i] = colors[i];
                    }
                }

                colors = newArr;
            }
        }
    }
}
