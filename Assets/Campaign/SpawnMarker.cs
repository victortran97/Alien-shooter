using UnityEngine;

namespace AlienCampaign
{
    public class SpawnMarker : MonoBehaviour
    {
        public int wave;
        public EnemyHealth enemy;
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, .75f);
        }
    }
}
