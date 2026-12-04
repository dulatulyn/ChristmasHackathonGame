using UnityEngine;

namespace Christmas.Heroes
{
    public class SlushWobble : MonoBehaviour
    {
        Transform[] blobs;
        Vector3[] baseScales;
        float[] phases;

        void Start()
        {
            int count = transform.childCount;
            blobs = new Transform[count];
            baseScales = new Vector3[count];
            phases = new float[count];
            for (int i = 0; i < count; i++)
            {
                blobs[i] = transform.GetChild(i);
                baseScales[i] = blobs[i].localScale;
                phases[i] = Random.Range(0f, Mathf.PI * 2f);
            }
        }

        void Update()
        {
            if (blobs == null) return;
            float t = Time.time * 6f;
            for (int i = 0; i < blobs.Length; i++)
            {
                float wobble = Mathf.Sin(t + phases[i]);
                var s = baseScales[i];
                blobs[i].localScale = new Vector3(s.x * (1f + wobble * 0.08f), s.y * (1f - wobble * 0.15f), s.z * (1f - wobble * 0.06f));
            }
            transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
