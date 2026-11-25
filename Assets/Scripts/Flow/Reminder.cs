using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using Unity.Notifications;
#endif

namespace PostureCheck
{
    /// <summary>
    /// The next-check reminder (step 3.5): one local notification, scheduled by the phone a few months
    /// ahead when the parent asks for it on the result screen. The app itself saves nothing; the phone's
    /// notification system holds the reminder. Scheduling again replaces the earlier reminder (fixed id).
    /// The text is generic (no result in it), since it can show on a lock screen.
    /// In the Editor nothing is scheduled; it only logs.
    /// </summary>
    public static class Reminder
    {
        public enum Outcome { Set, Denied, Unavailable }

        const int Id = 7001;
        const string ChannelId = "next_check";

        static bool s_Initialized;

        /// <summary>When the reminder would fire if set now: <see cref="AppConfig.ReminderSettings.months"/> ahead, at the configured hour.</summary>
        public static DateTime NextCheck(DateTime now)
        {
            var r = AppConfig.Current.reminder;
            var day = now.Date.AddMonths(Mathf.Clamp(r.months, 1, 24));
            return day.AddHours(Mathf.Clamp(r.hour, 0, 23));
        }

        /// <summary>The reminder date in words, e.g. "25 February 2027".</summary>
        public static string FormatDate(DateTime when) => when.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

        /// <summary>Asks for notification permission if needed, then schedules the reminder.</summary>
        public static IEnumerator Schedule(DateTime when, Action<Outcome> done)
        {
            var cfg = AppConfig.Current;
            string title = cfg.Line("reminder.title");
            string text = cfg.Line("reminder.text").Replace("{months}", cfg.reminder.months.ToString(CultureInfo.InvariantCulture));
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Outcome outcome;
            try
            {
                if (!s_Initialized)
                {
                    var args = NotificationCenterArgs.Default;
                    args.AndroidChannelId = ChannelId;
                    args.AndroidChannelName = cfg.Line("reminder.channel");
                    args.AndroidChannelDescription = cfg.Line("reminder.channelInfo");
                    NotificationCenter.Initialize(args);
                    s_Initialized = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Reminder: notifications unavailable ({e.Message})");
                done(Outcome.Unavailable);
                yield break;
            }

            var request = NotificationCenter.RequestPermission();
            yield return request;
            if (request.Status != NotificationsPermissionStatus.Granted)
            {
                done(Outcome.Denied);
                yield break;
            }
            try
            {
                NotificationCenter.CancelScheduledNotification(Id);
                NotificationCenter.ScheduleNotification(new Notification { Identifier = Id, Title = title, Text = text },
                                                        new NotificationDateTimeSchedule(when));
                Debug.Log($"Reminder: set for {when:yyyy-MM-dd HH:mm}");
                outcome = Outcome.Set;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Reminder: could not schedule ({e.Message})");
                outcome = Outcome.Unavailable;
            }
            done(outcome);
#else
            s_Initialized = true;
            Debug.Log($"Reminder (Editor, not scheduled): \"{title}\" / \"{text}\" at {when:yyyy-MM-dd HH:mm}");
            yield return null;
            done(Outcome.Set);
#endif
        }

        /// <summary>Opens the phone's notification settings for this app (after the parent said no).</summary>
        public static void OpenSettings()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            try { NotificationCenter.OpenNotificationSettings(); }
            catch (Exception e) { Debug.LogWarning($"Reminder: cannot open settings ({e.Message})"); }
#else
            Debug.Log("Reminder (Editor): would open the notification settings");
#endif
        }
    }
}
