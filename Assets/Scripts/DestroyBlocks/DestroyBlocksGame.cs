using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeonArcade
{
    public enum DestroyBlocksDifficulty { Easy, Normal, Hard }

    [DefaultExecutionOrder(-20)]
    public sealed class DestroyBlocksGame : MonoBehaviour
    {
        internal const float HalfWidth = 8f;
        internal const float BlockSpawnZ = 41f;
        const float BossWidth = HalfWidth * 2f;
        const float BossHeight = 11f;
        const float BossDepth = 16f;
        internal const float BossFrontZ = BlockSpawnZ + 3.5f;
        internal const float FarWall = BossFrontZ + BossDepth + 1f;
        internal const float RearWall = -4f;
        internal static readonly int[] UnlockOrder = { 0, 3, 1, 2, 4 };
        static readonly float[] UnlockTimes = { 0, 10, 30, 0, 60 };
        internal static readonly string[] ColorNames = { "RED", "YELLOW", "GREEN", "BLUE", "PURPLE" };
        static readonly Color[] Colors =
        {
            new Color(.95f, .035f, .09f), new Color(1, .88f, .06f),
            new Color(.08f, .82f, .3f), new Color(.025f, .4f, 1), new Color(.68f, .13f, .94f)
        };

        [SerializeField] Material visorMaterial;
        [SerializeField] VolumeProfile volumeProfile;
        readonly int[] powers = new int[5];
        DestroyBlocksPlayer player;
        DestroyBlocksHUD hud;
        DestroyBlocksSpawner spawner;
        AudioSource music, soundEffects;
        internal enum Sound { BlockBreak, GiantBreak, BombPickup, BombThrow, BombBlast, BlockImpact, FireBurn }
        readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(Sound)).Length];
        internal void PlaySound(Sound sound) => soundEffects.PlayOneShot(clips[(int)sound]);
        void SetEffectsVolume(float volume)
        {
            soundEffects.volume = volume;
            player.SetBeamVolume(volume);
        }
        void OnDestroy() => GameMenuOptions.EffectsVolumeChanged -= SetEffectsVolume;
        public void SetMusicVolume(float volume) => music.volume = volume;
        Transform view;
        float nextHeal = 5f;
        internal RectTransform RewardTarget(int color) => hud.RewardTarget(color);
        int unlockedCount;
        bool started;

        public DestroyBlocksDifficulty Difficulty {get;private set;}
        internal float BombFrequency => Difficulty==DestroyBlocksDifficulty.Normal ? 1.3f : 1f;
        internal float FireIntervalScale => Difficulty==DestroyBlocksDifficulty.Normal ? 2f : 1f;
        internal int AvailableColors(float elapsed) => UnlockedColorCount(elapsed,Difficulty);
        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        public bool Burned { get; private set; }
        public bool Cleared { get; private set; }
        public DestroyBlocksBoss Boss { get; private set; }
        public DestroyBlocksBombs Bombs { get; private set; }
        public PlayerHealth Health { get; private set; }
        public int SelectedColor { get; private set; }
        public int DestroyedBlocks { get; private set; }
        public float Elapsed { get; private set; }
        public event Action<string> GameEnded;
        public static Color BeamColor(int index) => Colors[index];
        public int AttackPower(int color) => powers[color];
        public bool IsColorUnlocked(int color) => powers[color] > 0;
        public static bool IsColorUnlocked(int color, float elapsed) => elapsed >= UnlockTimes[color];
        public static int UnlockedColorCount(float elapsed, DestroyBlocksDifficulty difficulty = DestroyBlocksDifficulty.Hard)
        {
            if (difficulty != DestroyBlocksDifficulty.Hard)
                return elapsed < 30f ? 2 : difficulty == DestroyBlocksDifficulty.Normal && elapsed >= 60f ? 4 : 3;
            int count = 0;
            while (count < UnlockOrder.Length && IsColorUnlocked(UnlockOrder[count], elapsed)) count++;
            return count;
        }

        void Awake()
        {
            gameObject.AddComponent<DestroyBlocksArena>().Build(volumeProfile);
            view = GetComponentInChildren<Camera>().transform;
            var capsule = new GameObject("DestroyBlocks Player");
            capsule.transform.SetParent(transform, false);
            Health = capsule.AddComponent<PlayerHealth>();
            Health.maxHealth = 300;
            Health.ResetHealth();
            player = capsule.AddComponent<DestroyBlocksPlayer>();
            player.Initialize(this, visorMaterial);
            gameObject.AddComponent<DestroyBlocksEffects>().Initialize(this, player);
            spawner = gameObject.AddComponent<DestroyBlocksSpawner>();
            Bombs = gameObject.AddComponent<DestroyBlocksBombs>();
            Bombs.Initialize(this, player, spawner);
            hud = DestroyBlocksHUD.Create(transform, this);
            Bombs.InventoryChanged += hud.Refresh;
            music = gameObject.AddComponent<AudioSource>();
            var effectsObject = new GameObject("Sound Effects");
            effectsObject.transform.SetParent(transform,false);
            soundEffects = effectsObject.AddComponent<AudioSource>();
            soundEffects.playOnAwake = false;
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
                clips[(int)sound] = Resources.Load<AudioClip>("Audio/" + sound);
            SetEffectsVolume(GameMenuOptions.EffectsVolume);
            GameMenuOptions.EffectsVolumeChanged += SetEffectsVolume;
            music.playOnAwake = false;
            SetMusicVolume(GameMenuOptions.MusicVolume);
            music.loop = true;
            music.spatialBlend = 0;
            music.clip = Resources.Load<AudioClip>("Audio/GameplayMusic");
        }

        public void BeginPlay(DestroyBlocksDifficulty difficulty)
        {
            if (started) return;
            Difficulty=difficulty;
            Bombs.ScheduleFirstDrop();
            GetComponent<DestroyBlocksEffects>().ScheduleFirstFire();
            started = true;
            IsRunning = true;
            hud.gameObject.SetActive(true);
            UnlockColors();
            spawner.Initialize(HalfWidth, BlockSpawnZ, player.transform.position.z, OnDestroyedBlock, player.transform,difficulty);
            var bossCenter = new Vector3(0, BossHeight * .5f, BossFrontZ + BossDepth * .5f);
            Boss = DestroyBlocksBoss.Create(this, spawner, bossCenter, new Vector3(BossWidth, BossHeight, BossDepth), OnBossDestroyed);
            if (music.clip != null) music.Play();
        }

        void Update()
        {
            if (!IsRunning || IsPaused) return;
            Elapsed += Time.deltaTime;
            if (Elapsed >= nextHeal)
            {
                int ticks = 1 + Mathf.FloorToInt((Elapsed - nextHeal) / 5f);
                nextHeal += ticks * 5f;
                Health.Recover(10 * ticks);
            }
            if (unlockedCount != AvailableColors(Elapsed)) UnlockColors();
            Boss.Tick(Elapsed);
            spawner.Tick(Elapsed);
        }

        void UnlockColors()
        {
            int count = AvailableColors(Elapsed);
            while (unlockedCount < count)
            {
                int color = UnlockOrder[unlockedCount++];
                powers[color] = 1;
                if (UnlockTimes[color] > 0) hud.Notify($"{ColorNames[color]} BEAM UNLOCKED", BeamColor(color));
            }
            hud.Refresh();
        }

        public void SelectColor(int color)
        {
            if (!IsRunning || IsPaused || !IsColorUnlocked(color)) return;
            SelectedColor = color;
            player.ChangeBeamColor(color);
            hud.Refresh();
        }

        void OnDestroyedBlock(int beamColor, int reward)
        {
            if (!IsRunning || IsPaused) return;
            PlaySound(Sound.BlockBreak);
            powers[beamColor] = (int)Math.Min(int.MaxValue, (long)powers[beamColor] + reward);
            DestroyedBlocks++;
            hud.Refresh();
        }

        internal void TakeImpact(DestroyBlocksBlock block)
        {
            if (!IsRunning || IsPaused) return;
            int color = block.ColorIndex;
            int remaining = block.Remaining;
            if (!block.ConsumeImpact()) return;
            PlaySound(Sound.BlockImpact);
            player.FlashImpact();
            Health.ApplyDamage(remaining, Time.time);
            TileEffectPopup.ShowAt(player.transform.position + Vector3.up * 2.35f, $"HP-{remaining}", Color.red, view);
            hud.Notify($"{ColorNames[color]}  IMPACT", BeamColor(color));
            hud.Refresh();
            if (Health.Current == 0) EndRound("Health depleted");
        }

        void OnBossDestroyed()
        {
            if (!IsRunning) return;
            PlaySound(Sound.GiantBreak);
            Cleared = true;
            DestroyedBlocks++;
            hud.Refresh();
            EndRound("Giant block destroyed");
        }

        public void HitFire()
        {
            if (!IsRunning || IsPaused) return;
            Burned = true;
            PlaySound(Sound.FireBurn);
            GetComponent<DestroyBlocksEffects>().IgnitePlayer();
            Health.ApplyDamage(Health.Current, Time.time);
            EndRound("Caught in the fire");
        }

        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            player.ResetInput();
            Bombs.CancelAim();
            if (paused) music.Pause();
            else if (IsRunning) music.UnPause();
        }

        void EndRound(string reason)
        {
            IsRunning = false;
            player.StopFiring();
            Bombs.CancelAim();
            spawner.Stop();
            music.Stop();
            GameEnded?.Invoke($"{reason}\n\nBLOCKS BROKEN   {DestroyedBlocks}\nSURVIVED   {Mathf.FloorToInt(Elapsed / 60):00}:{Mathf.FloorToInt(Elapsed % 60):00}");
        }
    }
}
