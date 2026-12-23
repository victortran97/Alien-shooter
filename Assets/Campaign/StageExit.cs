using UnityEngine;

namespace AlienCampaign
{
    public class StageExit : MonoBehaviour
    {
        public StageController stage;
        void OnTriggerStay2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerHealth>() == stage.player)
                stage.Advance();
        }
    }
}
