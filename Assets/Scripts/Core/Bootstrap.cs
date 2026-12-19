using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StubbornGull
{
    /// <summary>
    /// Entry point. Lives on one GameObject in the StubbornGull scene and assembles the whole
    /// game at startup: managers, the sea and islands, ships, camera and UI.
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        void Awake()
        {
            Time.timeScale = 1f;
            Application.targetFrameRate = 60;
            Physics2D.gravity = Vector2.zero;

            // Singletons (survive scene reloads).
            GameManager.EnsureInstance();
            GameManager.Instance.NewGame();
            AudioManager.EnsureInstance();

            Fx.Init();
            EnemyAI.All.Clear();

            new GameObject("[Wind]").AddComponent<WindSystem>();

            var world = new WorldBuilder();
            world.Build();

            // Camera.
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 7.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.36f, 0.67f, 0.86f);
            var follow = cam.GetComponent<CameraFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();

            // One global 2D light, so URP's lit sprite shader shows everything at full brightness.
            if (FindAnyObjectByType<Light2D>() == null)
            {
                var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Global;
                light.intensity = 1f;
                light.color = Color.white;
            }

            // The Stubborn Gull starts outside Low Tide, bow to the north.
            Harbor home = world.Harbors.Find(h => h.Def.Id == GameConfig.HomeHarborId);
            var player = EnemyFactory.CreatePlayer(home.DockPoint + Vector2.up * 1.5f, 0f);
            player.gameObject.AddComponent<PlayerGuides>().Init(player);
            player.Controllable = false; // not a target until the captain sets sail

            // Patrols.
            var zones = new List<PatrolZone>();
            foreach (var z in GameConfig.PatrolZones)
            {
                var zone = new GameObject("PatrolZone").AddComponent<PatrolZone>();
                zone.Init(z);
                zones.Add(zone);
            }

            new GameObject("[Waves]").AddComponent<WaveField>().Init(cam, 70);

            var ui = new GameObject("[UIManager]").AddComponent<UIManager>();
            ui.Build(player, world.Harbors);

            var flow = gameObject.AddComponent<GameFlow>();
            flow.Init(player, follow, ui, world.Harbors, zones);

            follow.Target = player.transform;
            follow.Snap();
            follow.Drift = true;
            ui.ShowTitle();
            flow.SetState(GameState.Title);

            if (AutoTest.Requested(out string dir)) gameObject.AddComponent<AutoTest>().OutputDir = dir;
#if AUTOPILOT
            else gameObject.AddComponent<Autopilot>();   // separate demo build only
#endif
        }
    }
}
