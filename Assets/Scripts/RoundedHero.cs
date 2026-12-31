using UnityEngine;

// All costumes point at the same skinned skeleton and attack controller.
[RequireComponent(typeof(Animator))]
public sealed class RoundedHero : MonoBehaviour
{
    public SkinnedMeshRenderer[] outfits;
    public RuntimeAnimatorController unarmed, rightGrip, bowGrip;
    static readonly string[] Attacks = { "Slash", "Fireball", "Heal", "Shoot", "Bless", "Punch" };
    [SerializeField, HideInInspector] int attack = 5;
    public string Skill => Attacks[attack];

    public void Equip(StickmanEquipment.Role role)
    {
        attack = (int)role;
        var controller = role == StickmanEquipment.Role.Archer ? bowGrip :
            role == StickmanEquipment.Role.Warrior || role == StickmanEquipment.Role.Healer ? rightGrip : unarmed;
        var animator = GetComponent<Animator>();
        if (controller && animator.runtimeAnimatorController != controller)
            animator.runtimeAnimatorController = controller;
        for (int i = 0; i < outfits.Length; i++)
            outfits[i].enabled = i == attack;
    }

    public void Cast()
    {
        if (Application.isPlaying && isActiveAndEnabled)
            GetComponent<Animator>().CrossFadeInFixedTime(Skill, .055f, 0, 0);
    }
}
