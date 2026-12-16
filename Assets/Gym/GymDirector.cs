using UnityEngine;

// Scene-only test controls. Never start the campaign checkpoint or phase loop.
public sealed class GymDirector : MonoBehaviour
{
    public Camera view;
    public GameObject player, hud;
    public ResourceNode[] nodes;
    public Animator preview;
    public Transform range;
    public GameObject[] tiers;
    public Zombie dummyPrefab;

    enum Station { Gather, Towers, Animation }
    Station station;
    Zombie dummy;
    int tier;
    float respawnAt;
    float speed = 1;
    float angle = 90;
    float distance = 3.6f;

    void Start()
    {
        SwitchTo(Station.Gather);
    }

    void SwitchTo(Station next)
    {
        station = next;
        bool gather = next == Station.Gather;
        hud.SetActive(gather);
        player.GetComponent<PlayerMovement>().enabled = gather;
        player.GetComponent<PlayerInteractor>().enabled = gather;
        range.gameObject.SetActive(next == Station.Towers);
        preview.gameObject.SetActive(next == Station.Animation);
        if (preview.isActiveAndEnabled) preview.speed = speed;
        SelectTier(tier);
    }

    void SelectTier(int index)
    {
        tier = index;
        for (int i = 0; i < tiers.Length; i++) tiers[i].SetActive(i == tier);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) SwitchTo(Station.Gather);
        if (Input.GetKeyDown(KeyCode.F2)) SwitchTo(Station.Towers);
        if (Input.GetKeyDown(KeyCode.F3)) SwitchTo(Station.Animation);
        if (station == Station.Gather)
        {
            if (Input.GetKeyDown(KeyCode.F5))
                foreach (var node in nodes)
                {
                    node.RestoreDurability();
                    node.gameObject.SetActive(true);
                }
        }
        else if (station == Station.Towers)
        {
            for (int i = 0; i < tiers.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SelectTier(i);
            if (dummy && dummy.IsDead)
            {
                dummy = null;
                respawnAt = Time.time + 1f;
            }
            if (!dummy && Time.time >= respawnAt)
            {
                dummy = Instantiate(dummyPrefab, range.position + Vector3.right * 7,
                    Quaternion.LookRotation(Vector3.left), range);
                dummy.SetFrozen(true);
            }
        }
        else
        {
            if (Input.GetKeyDown(KeyCode.Space)) speed = speed > 0 ? 0 : 1;
            if (Input.GetKeyDown(KeyCode.S)) speed = .25f;
            if (Input.GetKeyDown(KeyCode.R)) preview.Play(0, 0, 0);
            preview.speed = speed;
            angle += Input.GetAxisRaw("Horizontal") * Time.deltaTime * 90;
            distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * .3f, 1.8f, 8);
        }
    }

    void LateUpdate()
    {
        Vector3 focus = player.transform.position + Vector3.up * .6f;
        Vector3 offset = new Vector3(0, 10, -7);
        if (station == Station.Towers)
        {
            focus = range.position + new Vector3(3.5f, 1, 0);
            offset = new Vector3(0, 5, -10);
        }
        if (station == Station.Animation)
        {
            focus = preview.transform.position + new Vector3(0, .87f, .25f);
            offset = Quaternion.Euler(0, -angle, 0) * new Vector3(0, .35f, -distance);
        }
        view.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
    }

    void OnGUI()
    {
        string hint = station switch
        {
            Station.Gather => "WASD  Move     E  Gather     F5  Restore nodes",
            Station.Towers => $"1 - 4  Change tier     T{tier + 1}     Target HP  {(dummy ? dummy.CurrentHp : 0):0}",
            _ => $"Space  Pause / play     S  Slow     R  Restart     A/D  Orbit     Scroll  Zoom     {speed:0.##}x"
        };
        float w = Mathf.Min(565, Screen.width - 12);
        GUI.Box(new Rect((Screen.width - w) / 2, Screen.height - 64, w, 56),
            $"GYM     F1  Gather        F2  Towers        F3  Animation      /      {station}\n{hint}");
    }
}
