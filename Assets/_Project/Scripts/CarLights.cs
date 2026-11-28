using UnityEngine;

namespace SleepWell
{
    // Свет фар проезжающей машины: пятно ползёт по потолку от окна к изголовью раз в 12–25 секунд.
    // Retro PS1 считает свет точечным, поэтому двигаем сам источник, а не поворачиваем прожектор.
    public class CarLights : MonoBehaviour
    {
        static readonly Vector3 From = new(1.6f, 2.45f, 2.3f), To = new(-1.4f, 2.45f, -1.2f);

        Light lamp;
        float wait, sweep = -1;
        bool reverse;

        void Start()
        {
            lamp = GetComponent<Light>();
            lamp.intensity = 0;
            wait = Random.Range(4f, 10f);
        }

        void Update()
        {
            if (sweep < 0)
            {
                wait -= Time.deltaTime;
                if (wait > 0) return;
                sweep = 0;
                reverse = Random.value < 0.5f;
            }
            sweep += Time.deltaTime / 3f;
            float t = Mathf.Clamp01(sweep);
            transform.position = reverse ? Vector3.Lerp(To, From, t) : Vector3.Lerp(From, To, t);
            lamp.intensity = Mathf.Sin(Mathf.PI * t) * 2.5f;
            if (sweep < 1) return;
            sweep = -1;
            lamp.intensity = 0;
            wait = Random.Range(12f, 25f);
        }
    }
}
