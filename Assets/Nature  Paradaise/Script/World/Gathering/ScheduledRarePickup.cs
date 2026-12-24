using System;
using UnityEngine;

/// <summary>Creates a hidden pickup only during its authored calendar window.</summary>
[DisallowMultipleComponent]
public abstract class ScheduledRarePickup : MonoBehaviour
{
    const int MinutesPerDay = 24 * 60;

    [SerializeField] protected ItemSO item;
    [SerializeField, Min(1)] protected int year = 1;
    [SerializeField, Range(1, 4)] int month = 1;
    [SerializeField, Range(0, 23)] int startHour = 8;
    [SerializeField, Range(0, 24)] int endHour = 20;
    [SerializeField, Min(.1f)] float modelScale = 1f;

    static event Action SaveChanged;
    GameObject pickupObject;
    bool pickupCommitted, debugPickup;

    internal ItemSO PickupItem => item;
    internal bool HasBeenCollected => item != null && WasCollected(item.Id);

    internal static void RefreshAfterSaveChange() => SaveChanged?.Invoke();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => SaveChanged = null;

    protected void OnEnable()
    {
        TimeManager.OnMinute += Refresh;
        TimeManager.OnDay += Refresh;
        SaveChanged += ReloadPickup;
        Refresh();
    }

    protected void Start() => Refresh();

    protected void OnDisable()
    {
        TimeManager.OnMinute -= Refresh;
        TimeManager.OnDay -= Refresh;
        SaveChanged -= ReloadPickup;
        RemovePickup();
    }

    void ReloadPickup()
    {
        RemovePickup();
        Refresh();
    }

    protected bool TryGetDateWindow(int date, out int begin, out int end)
    {
        begin = end = 0;
        if (year < 1 || month < 1 || month > 4 || date < 1 || date > GameScheduleData.DaysInSeason(month - 1) ||
            startHour < 0 || startHour > 23 || endHour < 0 || endHour > 24 || startHour == endHour)
            return false;

        int midnight = (GameScheduleData.AbsoluteDay(year, month - 1, date) - 1) * MinutesPerDay;
        begin = midnight + startHour * 60;
        end = midnight + endHour * 60 + (endHour < startHour ? MinutesPerDay : 0);
        return true;
    }

    protected abstract bool TryGetActiveWindow(out int begin, out int end);
    protected abstract bool WasCollected(string itemId);
    protected virtual bool IsResolved(string itemId) => WasCollected(itemId);
    protected abstract void RecordPickup(string itemId, bool fromDebug);
    protected virtual void MarkExpired(string itemId) { }

    internal string DescribeDebugSchedule()
    {
        if (!TryGetActiveWindow(out int start, out int end)) return "Jadwal belum diatur";
        int firstDay = start / MinutesPerDay;
        GameScheduleData.Date(firstDay + 1, out int scheduleYear, out int season, out int date);
        string endDay = end / MinutesPerDay > firstDay && end % MinutesPerDay != 0 ? " esok" : "";
        string state = HasBeenCollected ? "Sudah dipungut" : debugPickup && pickupObject != null ? "Pickup tes aktif" : "Munculkan untuk tes";
        return $"{state} • Th. {scheduleYear}, bln. {season + 1}, tgl. {date} • {start / 60 % 24:00}.00–{end / 60 % 24:00}.00{endDay}";
    }

    internal bool TrySpawnForDebug(Vector3 position)
    {
        if (!TestingDebugMenu.Available || !isActiveAndEnabled || item == null || item.worldPrefab == null || HasBeenCollected)
            return false;

        if (pickupObject == null) CreatePickup();
        debugPickup = true;
        pickupObject.transform.position = position;
        pickupObject.GetComponent<WorldItemPickup>().SetDiscoveryClue(true);
        return true;
    }

    void Refresh()
    {
        if (debugPickup && pickupObject != null) return;
        var clock = TimeManager.Instance;
        if (clock == null || item == null || item.worldPrefab == null || !TryGetActiveWindow(out int start, out int end))
            return;

        if (IsResolved(item.Id))
        {
            if (!pickupCommitted) RemovePickup();
            return;
        }

        int now = (clock.day - 1) * MinutesPerDay + clock.hour * 60 + clock.minute;
        if (now < start || now >= end)
        {
            if (now >= end) MarkExpired(item.Id);
            RemovePickup();
            return;
        }

        if (pickupObject == null) CreatePickup();
    }

    void CreatePickup()
    {
        debugPickup = false;
        pickupObject = new GameObject(item.itemName);
        pickupObject.transform.SetParent(transform, false);
        var model = Instantiate(item.worldPrefab, pickupObject.transform, false);
        model.transform.localScale *= modelScale;
        var trigger = pickupObject.AddComponent<SphereCollider>();
        trigger.radius = .3f;
        trigger.isTrigger = true;
        var pickup = pickupObject.AddComponent<WorldItemPickup>();
        pickup.Initialize(item, onCollected: () =>
        {
            // Keep the object alive until the standard pickup animation ends.
            pickupCommitted = true;
            RecordPickup(item.Id, debugPickup);
        });
        pickup.SetDiscoveryClue(false);
    }

    void RemovePickup()
    {
        if (pickupObject != null)
        {
            pickupObject.SetActive(false);
            Destroy(pickupObject);
            pickupObject = null;
        }
        pickupCommitted = false;
        debugPickup = false;
    }

    protected void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(.60f, .83f, .42f);
        Gizmos.DrawWireSphere(transform.position, .35f);
    }
}
