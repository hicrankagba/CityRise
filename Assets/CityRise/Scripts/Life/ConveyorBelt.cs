using UnityEngine;

namespace CityRise.Life
{
    /// <summary>Üretim bandı: altındaki ürünler bant boyunca ilerler, sona gelen başa döner.</summary>
    public class ConveyorBelt : MonoBehaviour
    {
        public float length = 6f, speed = 0.35f;

        void Update()
        {
            float step = speed * Time.deltaTime;
            foreach (Transform t in transform)
            {
                var p = t.localPosition;
                p.x += step;
                if (p.x > length * 0.5f) p.x -= length;
                t.localPosition = p;
            }
        }
    }
}
