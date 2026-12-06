using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AnyRPGHudCleaner : MonoBehaviour
{
    public static AnyRPGHudCleaner Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInisialisasi()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("AnyRPGHudCleanerSystem");
            go.AddComponent<AnyRPGHudCleaner>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        StartCoroutine(SembunyikanHudBawahRoutine());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(SembunyikanHudBawahRoutine());
    }

    private IEnumerator SembunyikanHudBawahRoutine()
    {
        for (int i = 0; i < 12; i++)
        {
            SembunyikanActionBarDanXP();
            yield return new WaitForSeconds(0.35f);
        }
    }

    private void SembunyikanActionBarDanXP()
    {
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string typeName = mb.GetType().Name;

            if (typeName == "ActionBarController" ||
                typeName == "ActionBarManager" ||
                typeName == "XPBarController" ||
                typeName == "GamepadActionBar")
            {
                SembunyikanObjekAman(mb.gameObject);
            }
        }
    }

    private void SembunyikanObjekAman(GameObject target)
    {
        if (target == null) return;

        CanvasGroup cg = target.GetComponent<CanvasGroup>();
        if (cg == null)
            cg = target.AddComponent<CanvasGroup>();

        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;
        target.transform.localScale = Vector3.zero;
    }
}