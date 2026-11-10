using UnityEngine;

namespace CityRise.Game
{
    /// <summary>Arayüzde bir kutunun çevresinde kalan çerçeve: hedefle birlikte açılıp kapanır ve silinir.</summary>
    public class FollowRect : MonoBehaviour
    {
        public RectTransform target;
        RectTransform self;

        void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            if (self == null) self = (RectTransform)transform;
            bool on = target.gameObject.activeInHierarchy;
            foreach (var g in GetComponents<UnityEngine.UI.Graphic>()) g.enabled = on;
            if (!on) return;
            self.position = target.position;
            self.sizeDelta = target.rect.size + new Vector2(4, 4);
            self.pivot = target.pivot;
            self.anchorMin = self.anchorMax = new Vector2(0.5f, 0.5f);
        }
    }
}
