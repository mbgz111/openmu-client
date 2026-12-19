using System;
using System.Diagnostics;
using Client.Main.Controls;
using Microsoft.Xna.Framework;

namespace Client.Main.Graphics
{
    /// <summary>Which hour the world is lit for.</summary>
    public enum TimeOfDayMode
    {
        /// <summary>The classic look: the same daylight all the time.</summary>
        AlwaysDay,

        /// <summary>The game clock runs: morning, day, sunset and night follow each other.</summary>
        Cycle,
        Morning,
        Noon,
        Sunset,
        Night,
    }

    /// <summary>
    /// The light of the day in the worlds that have one (<see cref="WorldControl.HasTimeOfDay"/>). A game clock
    /// moves the sun from one side of the sky to the other, hands over to the moon for the night, and gives every
    /// hour its own light colour, ambient level and colour grade. Everywhere else, and with the option off, the
    /// values are the neutral daylight the renderer always had.
    /// </summary>
    public static class SunCycleManager
    {
        /// <summary>The sunlight colour of the renderer without a time of day.</summary>
        public static readonly Vector3 DaylightColor = new(1f, 0.95f, 0.85f);

        // The sun is up between these hours; the moon lights the rest. At both hours the light is at zero strength,
        // so the change of direction cannot be seen.
        private const float SunriseHour = 5.5f, SunsetHour = 19f;
        // Lowest and highest slope of the light. A sun flat on the horizon stretches the shadow map over the whole
        // map, and one straight overhead leaves no shadow to see.
        private const float LowAltitude = 0.42f, HighAltitude = 0.9f;
        // The night passes faster than the day: it is there for the mood, not to play half the time in the dark.
        private const float NightClockSpeed = 2.5f;
        private const float StartHour = 9f;
        // The direction only changes once it is this far off (cosine of half a degree): every change makes the
        // shadow map choose its casters again.
        private const float DirectionStepCosine = 0.99996f;

        private static readonly Vector3 MoonDirection = Vector3.Normalize(new Vector3(0.5f, -0.4f, -0.8f));

        private readonly struct Key
        {
            public Key(float hour, Vector3 light, float sun, float shadow, float ambient, Vector3 tint, Vector3 lift, float saturation, float glow)
            {
                Hour = hour;
                Light = light;
                Sun = sun;
                Shadow = shadow;
                Ambient = ambient;
                Tint = tint;
                Lift = lift;
                Saturation = saturation;
                Glow = glow;
            }

            public float Hour { get; }
            public Vector3 Light { get; }
            public float Sun { get; }
            public float Shadow { get; }
            public float Ambient { get; }
            public Vector3 Tint { get; }
            public Vector3 Lift { get; }
            public float Saturation { get; }
            public float Glow { get; }
        }

        private static readonly Vector3 MoonLight = new(0.55f, 0.68f, 1f);
        private static readonly Vector3 NightTint = new(0.58f, 0.8f, 1.34f);
        // The day of the cycle is a sunnier one than the flat classic light: stronger sun, a touch more colour.
        private static readonly Vector3 DayTint = new(1.03f, 1.01f, 0.96f);
        private static readonly Vector3 NightLift = new(0f, 0.012f, 0.045f);

        // Hour, light colour, sun strength, shadow strength, ambient level, ambient tint, grade lift, saturation, glow.
        private static readonly Key[] Keys =
        {
            new(0f, MoonLight, 1.1f, 0.6f, 0.58f, NightTint, NightLift, 0.9f, 1.6f),
            new(4.5f, MoonLight, 1.1f, 0.6f, 0.58f, NightTint, NightLift, 0.9f, 1.6f),
            new(SunriseHour, new Vector3(0.8f, 0.7f, 0.8f), 0f, 0f, 0.62f, new Vector3(0.88f, 0.86f, 1.02f), new Vector3(0.02f, 0.01f, 0.03f), 0.95f, 1.3f),
            new(6.75f, new Vector3(1f, 0.76f, 0.52f), 2.1f, 0.95f, 0.9f, new Vector3(1.1f, 0.96f, 0.84f), new Vector3(0.03f, 0.014f, 0.01f), 1.1f, 1.2f),
            new(8.5f, DaylightColor, 1.7f, 1f, 1.12f, DayTint, Vector3.Zero, 1.08f, 1f),
            new(16f, DaylightColor, 1.7f, 1f, 1.12f, DayTint, Vector3.Zero, 1.08f, 1f),
            new(17.75f, new Vector3(1f, 0.56f, 0.3f), 2.3f, 1f, 0.8f, new Vector3(1.18f, 0.88f, 0.7f), new Vector3(0.04f, 0.01f, 0f), 1.16f, 1.25f),
            new(SunsetHour, new Vector3(0.75f, 0.6f, 0.8f), 0f, 0f, 0.6f, new Vector3(0.9f, 0.82f, 1.02f), new Vector3(0.02f, 0.008f, 0.03f), 0.95f, 1.35f),
            new(20.5f, MoonLight, 1.1f, 0.6f, 0.58f, NightTint, NightLift, 0.9f, 1.6f),
            new(24f, MoonLight, 1.1f, 0.6f, 0.58f, NightTint, NightLift, 0.9f, 1.6f),
        };

        private static float _clockHour = StartHour;
        private static float _currentTimeOfDay = 12f;
        private static long _lastTicks;
        private static bool _overridingDirection;
        private static Vector3 _configuredDirection;
        private static Vector3 _baseSunDirection;

        static SunCycleManager()
        {
            _baseSunDirection = Constants.SUN_DIRECTION;
            if (_baseSunDirection.LengthSquared() < 0.001f)
                _baseSunDirection = new Vector3(-1f, 0f, -1f);
            _baseSunDirection.Normalize();
            _configuredDirection = _baseSunDirection;
        }

        /// <summary>
        /// The configured sun direction, normalized and unaffected by the time of day. Baked lighting uses it.
        /// </summary>
        public static Vector3 BaseSunDirection => _baseSunDirection;

        /// <summary>Hour of the world's day (0-24). Noon where there is no time of day.</summary>
        public static float CurrentTimeOfDay => _currentTimeOfDay;

        /// <summary>True while the world on screen is lit by its hour.</summary>
        public static bool Active { get; private set; }

        /// <summary>
        /// False: the moon lights the night and casts shadows as the sun does, so nothing is switched off for it.
        /// </summary>
        public static bool IsNight => false;

        /// <summary>How dark the hour is: 0 by day, 1 in the middle of the night. Lamps and fires grow with it.</summary>
        public static float Darkness { get; private set; }

        /// <summary>Ambient light of the hour against daylight (1 = day).</summary>
        public static float AmbientMultiplier { get; private set; } = 1f;

        /// <summary>Strength of the sun or the moon against the configured sun strength.</summary>
        public static float SunStrengthMultiplier { get; private set; } = 1f;

        /// <summary>Strength of the shadows against the configured shadow strength.</summary>
        public static float ShadowStrengthMultiplier { get; private set; } = 1f;

        /// <summary>Colour of the sun or the moon.</summary>
        public static Vector3 LightColor { get; private set; } = DaylightColor;

        /// <summary>
        /// Colour of the light that is everywhere at this hour: gold in the morning, orange at sunset, blue under
        /// the moon. It colours the baked light of the ground and the ambient light of the models, so the lamps
        /// and fires added on top keep their own warm colour.
        /// </summary>
        public static Vector3 AmbientTint { get; private set; } = Vector3.One;

        /// <summary><see cref="AmbientTint"/> at the level of the hour (<see cref="AmbientMultiplier"/>).</summary>
        public static Vector3 AmbientColor => AmbientTint * AmbientMultiplier;

        /// <summary>Colour grade of the hour, applied on top of the world's own grade.</summary>
        public static Vector3 GradeLift { get; private set; } = Vector3.Zero;
        public static float GradeSaturation { get; private set; } = 1f;

        /// <summary>How much more the bright things glow at this hour (1 = day).</summary>
        public static float GlowMultiplier { get; private set; } = 1f;

        /// <summary>The mode the options show: the cycle switch and the fixed hour together.</summary>
        public static TimeOfDayMode Mode
        {
            get
            {
                if (!Constants.ENABLE_DAY_NIGHT_CYCLE)
                    return TimeOfDayMode.AlwaysDay;
                return Constants.TIME_OF_DAY_FIXED_HOUR switch
                {
                    < 0f => TimeOfDayMode.Cycle,
                    < 8f => TimeOfDayMode.Morning,
                    < 15f => TimeOfDayMode.Noon,
                    < 19f => TimeOfDayMode.Sunset,
                    _ => TimeOfDayMode.Night,
                };
            }
            set
            {
                Constants.ENABLE_DAY_NIGHT_CYCLE = value != TimeOfDayMode.AlwaysDay;
                Constants.TIME_OF_DAY_FIXED_HOUR = value switch
                {
                    TimeOfDayMode.Morning => 6.9f,
                    TimeOfDayMode.Noon => 12.5f,
                    TimeOfDayMode.Sunset => 17.6f,
                    TimeOfDayMode.Night => 23f,
                    _ => -1f,
                };
                if (value == TimeOfDayMode.AlwaysDay)
                    ResetToDefault();
            }
        }

        /// <summary>Moves the clock and sets the light of the hour. Called once a frame.</summary>
        public static void Update()
        {
            long now = Stopwatch.GetTimestamp();
            float elapsed = _lastTicks == 0 ? 0f : Math.Clamp((float)((now - _lastTicks) / (double)Stopwatch.Frequency), 0f, 0.5f);
            _lastTicks = now;

            if (!Constants.ENABLE_DAY_NIGHT_CYCLE)
            {
                if (Active || _overridingDirection)
                    ResetToDefault();
                return;
            }

            // The clock keeps running in the worlds without a sky, so the hour is the same on the way back.
            float dayMinutes = Math.Max(1f, Constants.DAY_LENGTH_MINUTES);
            float speed = IsMoonHour(_clockHour) ? NightClockSpeed : 1f;
            _clockHour = (_clockHour + elapsed * speed * 24f / (dayMinutes * 60f)) % 24f;

            bool worldHasSky = MuGame.Instance?.ActiveScene?.World is WorldControl { HasTimeOfDay: true };
            if (!worldHasSky)
            {
                if (Active || _overridingDirection)
                    ResetToDefault();
                return;
            }

            float hour = Constants.TIME_OF_DAY_FIXED_HOUR >= 0f ? Constants.TIME_OF_DAY_FIXED_HOUR % 24f : _clockHour;
            _currentTimeOfDay = hour;
            Active = true;

            Sample(hour, out Key key);
            LightColor = key.Light;
            SunStrengthMultiplier = key.Sun;
            ShadowStrengthMultiplier = key.Shadow;
            AmbientMultiplier = key.Ambient;
            AmbientTint = key.Tint;
            GradeLift = key.Lift;
            GradeSaturation = key.Saturation;
            GlowMultiplier = key.Glow;
            Darkness = Math.Clamp((1f - key.Ambient) * 2f, 0f, 1f);

            if (!_overridingDirection)
            {
                // What the options had set comes back when the world or the option changes.
                _configuredDirection = Constants.SUN_DIRECTION;
                _overridingDirection = true;
            }

            Vector3 direction = DirectionAt(hour);
            Vector3 current = Constants.SUN_DIRECTION;
            if (current.LengthSquared() < 0.001f || Vector3.Dot(Vector3.Normalize(current), direction) < DirectionStepCosine)
                Constants.SUN_DIRECTION = direction;
        }

        private static bool IsMoonHour(float hour) => hour < SunriseHour || hour >= SunsetHour;

        /// <summary>Direction the light travels at an hour: the sun crosses the sky by day, the moon stands still.</summary>
        private static Vector3 DirectionAt(float hour)
        {
            if (IsMoonHour(hour))
                return MoonDirection;

            float t = (hour - SunriseHour) / (SunsetHour - SunriseHour);
            float altitude = MathHelper.Lerp(LowAltitude, HighAltitude, MathF.Sin(t * MathHelper.Pi));
            return Vector3.Normalize(new Vector3(-MathF.Cos(t * MathHelper.Pi), 0.35f, -altitude));
        }

        private static void Sample(float hour, out Key result)
        {
            int next = 1;
            while (next < Keys.Length - 1 && Keys[next].Hour <= hour)
                next++;
            Key a = Keys[next - 1], b = Keys[next];
            float span = b.Hour - a.Hour;
            float t = span <= 0.0001f ? 0f : Math.Clamp((hour - a.Hour) / span, 0f, 1f);
            t = t * t * (3f - 2f * t);
            result = new Key(
                hour,
                Vector3.Lerp(a.Light, b.Light, t),
                MathHelper.Lerp(a.Sun, b.Sun, t),
                MathHelper.Lerp(a.Shadow, b.Shadow, t),
                MathHelper.Lerp(a.Ambient, b.Ambient, t),
                Vector3.Lerp(a.Tint, b.Tint, t),
                Vector3.Lerp(a.Lift, b.Lift, t),
                MathHelper.Lerp(a.Saturation, b.Saturation, t),
                MathHelper.Lerp(a.Glow, b.Glow, t));
        }

        /// <summary>Sun strength of the options at this hour.</summary>
        public static float GetEffectiveSunStrength() => Constants.SUN_STRENGTH * SunStrengthMultiplier;

        /// <summary>Shadow strength of the options at this hour.</summary>
        public static float GetEffectiveShadowStrength() =>
            Math.Clamp(Constants.SUN_SHADOW_STRENGTH * ShadowStrengthMultiplier, 0f, 1f);

        /// <summary>Hour and light of the moment, for the diagnostics overlay.</summary>
        public static string GetDebugInfo()
        {
            if (!Active)
                return "Time of day: off";

            int hours = (int)_currentTimeOfDay;
            int minutes = (int)((_currentTimeOfDay - hours) * 60);
            return $"Time: {hours:D2}:{minutes:D2} ({(IsMoonHour(_currentTimeOfDay) ? "moon" : "sun")}) ambient {AmbientMultiplier:F2}";
        }

        /// <summary>Back to the plain daylight and the sun direction of the options.</summary>
        public static void ResetToDefault()
        {
            if (_overridingDirection)
            {
                Constants.SUN_DIRECTION = _configuredDirection;
                _overridingDirection = false;
            }

            Active = false;
            _currentTimeOfDay = 12f;
            SunStrengthMultiplier = 1f;
            ShadowStrengthMultiplier = 1f;
            AmbientMultiplier = 1f;
            LightColor = DaylightColor;
            AmbientTint = Vector3.One;
            GradeLift = Vector3.Zero;
            GradeSaturation = 1f;
            GlowMultiplier = 1f;
            Darkness = 0f;
        }
    }
}
