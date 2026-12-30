using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase0PlayModeTests
    {
        [UnityTest]
        public IEnumerator WormWakeScene_HasPixelPerfectCameraAndSingleInputSystemEventSystem()
        {
            var loadOp = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "WormWake scene must be in Build Settings.");
            while (!loadOp.isDone) yield return null;
            yield return null;

            var cam = Camera.main;
            Assert.IsNotNull(cam, "Main Camera must exist.");
            Assert.IsTrue(cam.orthographic, "Camera must be orthographic.");
            Assert.IsFalse(cam.allowHDR, "HDR must be disabled.");
            Assert.IsFalse(cam.allowMSAA, "MSAA must be disabled.");

            var pp = cam.GetComponent<PixelPerfectCamera>();
            Assert.IsNotNull(pp, "URP PixelPerfectCamera must be attached.");
            Assert.AreEqual(16, pp.assetsPPU);
            Assert.AreEqual(216, pp.refResolutionX);
            Assert.AreEqual(384, pp.refResolutionY);
            Assert.AreEqual(PixelPerfectCamera.GridSnapping.PixelSnapping, pp.gridSnapping);
            Assert.AreEqual(PixelPerfectCamera.CropFrame.Pillarbox, pp.cropFrame);

            Assert.AreEqual(1f / 60f, Time.fixedDeltaTime, 0.0005f, "Fixed timestep must be 1/60s.");

            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, eventSystems.Length, "Scene must contain exactly one EventSystem.");
            Assert.IsNotNull(eventSystems[0].GetComponent<InputSystemUIInputModule>(), "EventSystem must use InputSystemUIInputModule.");

            Assert.IsNotNull(GameStateManager.Instance, "GameStateManager must be present.");
            Assert.IsNotNull(GameStateManager.Instance.Tuning, "GameStateManager tuning must be wired.");
            Assert.IsNotNull(PoolManager.Instance, "PoolManager must be present.");
        }

        [UnityTest]
        public IEnumerator PoolManager_PrewarmSpawnTokenGuardAndReturnAllActive()
        {
            var poolGo = new GameObject("TestPoolManager");
            var pool = poolGo.AddComponent<PoolManager>();
            var prefab = new GameObject("TestPooledItem");
            prefab.SetActive(false);

            yield return null;

            pool.RegisterPrefab("item", prefab, 2);
            Assert.AreEqual(0, pool.ActiveCount("item"));

            var a = pool.Spawn("item", Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(a);
            Assert.IsTrue(a.activeInHierarchy);
            Assert.AreEqual(1, pool.ActiveCount("item"));

            int staleToken = pool.GetSpawnToken(a);
            pool.Despawn(a);
            Assert.AreEqual(0, pool.ActiveCount("item"));

            var b = pool.Spawn("item", Vector3.right, Quaternion.identity);
            Assert.AreSame(a, b, "Pool should reuse despawned instance.");
            Assert.IsFalse(pool.DespawnIfTokenMatches(b, staleToken), "Stale token must not despawn reused instance.");
            Assert.AreEqual(1, pool.ActiveCount("item"));

            int freshToken = pool.GetSpawnToken(b);
            Assert.IsTrue(pool.DespawnIfTokenMatches(b, freshToken));
            Assert.AreEqual(0, pool.ActiveCount("item"));

            pool.Spawn("item", Vector3.up, Quaternion.identity);
            pool.Spawn("item", Vector3.down, Quaternion.identity);
            Assert.AreEqual(2, pool.ActiveCount("item"));

            pool.ReturnAllActive();
            Assert.AreEqual(0, pool.ActiveCount("item"));

            Object.Destroy(prefab);
            Object.Destroy(poolGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameStateManager_TransitionsPauseTimeScaleCleanly()
        {
            GameEvents.ClearAllListeners();
            var go = new GameObject("TestGameStateManager");
            var manager = go.AddComponent<GameStateManager>();
            yield return null;

            GameState? lastEvent = null;
            GameEvents.OnGameStateChanged += state => lastEvent = state;

            manager.SetState(GameState.Playing);
            Assert.AreEqual(GameState.Playing, manager.CurrentState);
            Assert.AreEqual(GameState.Playing, lastEvent);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            manager.SetState(GameState.Paused);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            manager.SetState(GameState.Playing);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            manager.SetState(GameState.Paused);
            Object.Destroy(go);
            yield return null;

            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Destroying GameStateManager must restore timeScale to 1.");
            GameEvents.ClearAllListeners();
        }
    }
}
