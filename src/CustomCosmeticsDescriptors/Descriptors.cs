using System.Collections.Generic;
using UnityEngine;
// Descripits things

public class CosmeticBehaviour : MonoBehaviour
{
    public string button;
    public List<GameObject> objectsToToggle = new List<GameObject>();
}

public class HoldableDescriptor : MonoBehaviour
{
    public string Name = "";
    public string Author = "";
    public string Description = "";
    public GameObject leftHandObject;
    public GameObject rightHandObject;
    public bool customColours = false;
    public string id;
    public List<CosmeticBehaviour> behaviours = new List<CosmeticBehaviour>();
    public bool gunEnabled = false;
    public bool audioMode;
    public AudioClip shootSound;
    public float bulletSpeed;
    public float bulletCooldown;
    public GameObject bulletObject;
    public bool vibra;
    public float strenth = 0.25f;
    public float sTime = 0.5f;
    public float bulletMultiply;
}

public class HatDescriptor : MonoBehaviour
{
    public string Name = "";
    public string Author = "";
    public string Description = "";
    public bool customColours = false;
    public string id;
    public List<CosmeticBehaviour> behaviours = new List<CosmeticBehaviour>();
}

public class BadgeDescriptor : MonoBehaviour
{
    public string Name = "";
    public string Author = "";
    public string Description = "";
    public bool customColours = false;
    public string id;
    public List<CosmeticBehaviour> behaviours = new List<CosmeticBehaviour>();
}

public class MaterialDescriptor : MonoBehaviour
{
    public string Name = "";
    public string Author = "";
    public string Description = "";
    public bool customColours = false;
    public string id;
}

// cosmetic descriptior credits go to wyzer (he the goat)