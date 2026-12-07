using UnityEngine;

namespace PokeMaster.Map
{
    /// <summary>
    /// Trigger placed at the original UE3 ChuanSongMen portal mesh to travel between
    /// ResearchLab (Ngoại Vi & Viện Nghiên Cứu) and CenterCity (Trung Tâm Chủ Thành).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MapPortalTrigger : MonoBehaviour
    {
        [SerializeField] private string targetSceneName = "CenterCity";
        [SerializeField] private float activationCooldown = 2.0f;
        [SerializeField] private Transform beaconVisual;

        private float _readyTime;

        public void Configure(string targetScene, Transform beacon = null)
        {
            targetSceneName = targetScene;
            beaconVisual = beacon;
        }

        private void Awake()
        {
            var col = GetComponent<Collider>();
            if (col != null)
                col.isTrigger = true;
            _readyTime = Time.time + activationCooldown;
        }

        private void Update()
        {
            if (beaconVisual != null)
            {
                beaconVisual.Rotate(Vector3.up, 45f * Time.deltaTime, Space.Self);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < _readyTime)
                return;
            if (!other.CompareTag("Player"))
                return;

            _readyTime = Time.time + activationCooldown;
            MapSceneLoader.LoadMap(targetSceneName);
        }
    }
}
