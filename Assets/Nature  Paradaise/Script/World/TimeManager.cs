using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Jam dan kalender 24 jam yang mengubah waktu nyata menjadi waktu game,
/// mengirim event pergantian jam/hari, dan mendukung pause lock multi-owner.
/// </summary>
public class TimeManager : MonoBehaviour
{
    public static TimeManager Instance;

    public static event Action OnMinute;
    public static event Action OnHour;
    /// <summary>Daily reset untuk sistem yang harus memproses kondisi hari lama sebelum kalender berganti.</summary>
    public static event Action OnBeforeDayChange;
    public static event Action OnDay;
    public int minute = 0;
    public int hour = 6;
    public int day = 1;

    [Header("Time Speed")]
    [Tooltip("Durasi real-time untuk satu hari penuh (24 jam) dalam menit. Contoh: 15 = satu hari game berlangsung 15 menit nyata.")]
    [SerializeField, Min(0.1f)] float realMinutesPerFullDay = 15f;

    // Jam game maju per 10 menit. Satu hari penuh berisi 144 tick.
    const float GameTicksPerFullDay = 24f * 6f;
    float SecondsPerGameTick => Mathf.Max(0.01f, realMinutesPerFullDay * 60f / GameTicksPerFullDay);

    public float RealMinutesPerFullDay => realMinutesPerFullDay;

    float timer;
    readonly HashSet<object> pauseOwners = new();
    bool manualPause;
    int pauseGeneration;

    public bool IsPaused => manualPause || pauseOwners.Count > 0;

    /// <summary>Jam desimal yang ikut bergerak halus di antara tick 10 menit.</summary>
    public float CurrentTimeHours
    {
        get
        {
            float tickProgress = Mathf.Clamp01(timer / SecondsPerGameTick);
            return Mathf.Repeat(hour + minute / 60f + tickProgress / 6f, 24f);
        }
    }

    public float DayProgress => CurrentTimeHours / 24f;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    /// <summary>
    /// Visiting: the clock shows the host's time. It never turns the day by itself; the host sends its farm anew
    /// each morning, so nothing here grows, sells or respawns twice.
    /// </summary>
    public bool Following { get; private set; }

    public void SetFollowing(bool value) { Following = value; timer = 0f; }

    public void FollowClock(int hostHour, int hostMinute)
    {
        if (!Following || hour == hostHour && minute == hostMinute) return;
        bool newHour = hour != hostHour;
        hour = Mathf.Clamp(hostHour, 0, 23);
        minute = Mathf.Clamp(hostMinute, 0, 59);
        timer = 0f;
        OnMinute?.Invoke();
        if (newHour) OnHour?.Invoke();
    }

    void Update()
    {
        if (Following)
        {
            if (CoopSession.HostAway) { WalkAlone(); return; }
            timer = Mathf.Min(timer + Time.deltaTime, SecondsPerGameTick);
            return;
        }
        if (IsPaused)
            return;

        timer += Time.deltaTime;
        // While menjaga waktu tetap akurat apabila terjadi frame drop panjang.
        while (!IsPaused && timer >= SecondsPerGameTick)
        {
            timer -= SecondsPerGameTick;
            AdvanceMinute();
        }
    }

    /// <summary>
    /// On the farm of someone who is away the hours pass for the visitor only. Nothing grows or is sold overnight: that
    /// happens in the owner's own game, which goes on from its own save.
    /// </summary>
    void WalkAlone()
    {
        if (IsPaused) return;
        timer += Time.deltaTime;
        while (timer >= SecondsPerGameTick)
        {
            timer -= SecondsPerGameTick;
            minute += 10;
            bool newHour = minute >= 60;
            if (newHour)
            {
                minute = 0;
                if (++hour >= 24) { hour = 0; day++; }
            }
            OnMinute?.Invoke();
            if (newHour) OnHour?.Invoke();
        }
    }

    void AdvanceMinute()
    {
        minute += 10;
        OnMinute?.Invoke();

        if (minute >= 60)
        {
            minute = 0;
            hour++;
            OnHour?.Invoke();

            if (hour >= 24)
            {
                OnBeforeDayChange?.Invoke();
                hour = 0;
                day++;
                OnDay?.Invoke();
            }
        }
    }

    /// <summary>Memajukan waktu aksi instan dalam tick 10 menit dan tetap mengirim event kalender.</summary>
    public void AdvanceMinutes(int gameMinutes)
    {
        if (Following) return;
        int ticks = Mathf.CeilToInt(Mathf.Max(0, gameMinutes) / 10f);
        int pausesBeforeAction=pauseGeneration;
        for (int index = 0; index < ticks; index++)
        {
            AdvanceMinute();
            // A cooking UI can already own a pause. Stop only when a clock callback adds a new one (e.g. forced sleep).
            if(IsPaused && pauseGeneration!=pausesBeforeAction)break;
        }
        timer = 0f;
    }

    /// <summary>Memajukan kalender satu hari dan mengatur waktu ke jam bangun.</summary>
    public void AdvanceToNextDay(int wakeHour = 6)
    {
        if (Following) return;
        OnBeforeDayChange?.Invoke();
        minute = 0;
        hour = Mathf.Clamp(wakeHour, 0, 23);
        day++;
        timer = 0f;
        OnMinute?.Invoke();
        OnHour?.Invoke();
        OnDay?.Invoke();
    }

    /// <summary>Mengubah jam tanpa memproses Daily Reset lagi; dipakai saat hari sudah berganti di 00:00.</summary>
    public void SetClockSameDay(int targetHour, int targetMinute = 0)
    {
        if (Following) return;
        hour = Mathf.Clamp(targetHour, 0, 23);
        minute = Mathf.Clamp(targetMinute / 10 * 10, 0, 50);
        timer = 0f;
        OnMinute?.Invoke();
        OnHour?.Invoke();
    }

    /// <summary>Menahan waktu untuk satu owner; waktu aktif kembali setelah seluruh owner melepas lock.</summary>
    public void AcquirePause(object owner)
    {
        if (owner != null)
            if(pauseOwners.Add(owner))pauseGeneration++;
    }

    /// <summary>Melepas pause lock milik caller.</summary>
    public void ReleasePause(object owner)
    {
        if (owner != null)
            pauseOwners.Remove(owner);
    }

    public void SetPaused(bool paused) => manualPause = paused;

    void OnValidate()
    {
        realMinutesPerFullDay = Mathf.Max(0.1f, realMinutesPerFullDay);
    }
}
