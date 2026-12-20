using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class CheckpointTrigger : MonoBehaviour
{
    [Min(1)] [SerializeField] private int order = 1;
    [SerializeField] private Transform humanSpawn;
    [SerializeField] private Transform robotSpawn;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger=true;
        var rb=GetComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
    }
    private void OnTriggerEnter(Collider other) => TrySave(other);
    private void OnTriggerStay(Collider other) => TrySave(other);
    private void TrySave(Collider other)
    {
        var nm=NetworkManager.Singleton;
        if(nm==null||!nm.IsServer||!nm.IsListening)return;
        var h=other.GetComponentInParent<PlayerHealth>();
        if(h==null||!h.IsSpawned||!h.NetworkObject.IsPlayerObject)return;
        var role=h.GetComponent<PlayerRole>();
        if(role==null)return;
        Transform point=role.IsHuman?humanSpawn:role.IsRobot?robotSpawn:null;
        if(point!=null) h.SaveCheckpoint(order,point);
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.color=Color.cyan;
        foreach(var t in new[]{humanSpawn,robotSpawn})
        if(t!=null){Gizmos.DrawWireSphere(t.position,0.25f);Gizmos.DrawRay(t.position,t.forward);}
    }
}
