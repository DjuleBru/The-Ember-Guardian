using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UltraWidePanelResizer : MonoBehaviour {
    [Header("ULTRA WIDE - STRETCHED (RectTransform: Left / Bottom / Right / Top)")]

    [Tooltip("RectTransform.offsetMin.x => Left")]
    [SerializeField] private float ultraWidePanelOffsetMinX;

    [Tooltip("RectTransform.offsetMin.y => Bottom")]
    [SerializeField] private float ultraWidePanelOffsetMinY;

    [Tooltip("RectTransform.offsetMax.x => Right")]
    [SerializeField] private float ultraWidePanelOffsetMaxX;

    [Tooltip("RectTransform.offsetMax.y => Top")]
    [SerializeField] private float ultraWidePanelOffsetMaxY;

    [Header("ULTRA WIDE - NON STRETCHED (RectTransform: Pos X / Pos Y / Width / Height)")]

    [Tooltip("RectTransform.anchoredPosition.x => Pos X")]
    [SerializeField] private float ultraWidePanelPosX;

    [Tooltip("RectTransform.anchoredPosition.y => Pos Y")]
    [SerializeField] private float ultraWidePanelPosY;

    [Tooltip("RectTransform.sizeDelta.x => Width")]
    [SerializeField] private float ultraWidePanelWidth;

    [Tooltip("RectTransform.sizeDelta.y => Height")]
    [SerializeField] private float ultraWidePanelHeight;

    [Header("SUPER ULTRA WIDE (32:9) - If disabled, ultra wide values are used")]

    [SerializeField] private bool useSuperUltraWideValues;

    [Header("SUPER ULTRA WIDE - STRETCHED (RectTransform: Left / Bottom / Right / Top)")]

    [Tooltip("RectTransform.offsetMin.x => Left")]
    [SerializeField] private float superUltraWidePanelOffsetMinX;

    [Tooltip("RectTransform.offsetMin.y => Bottom")]
    [SerializeField] private float superUltraWidePanelOffsetMinY;

    [Tooltip("RectTransform.offsetMax.x => Right")]
    [SerializeField] private float superUltraWidePanelOffsetMaxX;

    [Tooltip("RectTransform.offsetMax.y => Top")]
    [SerializeField] private float superUltraWidePanelOffsetMaxY;

    [Header("SUPER ULTRA WIDE - NON STRETCHED (RectTransform: Pos X / Pos Y / Width / Height)")]

    [Tooltip("RectTransform.anchoredPosition.x => Pos X")]
    [SerializeField] private float superUltraWidePanelPosX;

    [Tooltip("RectTransform.anchoredPosition.y => Pos Y")]
    [SerializeField] private float superUltraWidePanelPosY;

    [Tooltip("RectTransform.sizeDelta.x => Width")]
    [SerializeField] private float superUltraWidePanelWidth;

    [Tooltip("RectTransform.sizeDelta.y => Height")]
    [SerializeField] private float superUltraWidePanelHeight;

    [Header("VERTICAL MODE (RectTransform: Pos X / Pos Y / Width / Height)")]

    [Tooltip("RectTransform.anchoredPosition.x => Pos X")]
    [SerializeField] private float verticalPanelPosX;
    [Tooltip("RectTransform.anchoredPosition.y => Pos Y")]
    [SerializeField] private float verticalPanelPosY;
    [Tooltip("RectTransform.sizeDelta.x => Width")]
    [SerializeField] private float verticalPanelWidth;
    [Tooltip("RectTransform.sizeDelta.y => Height")]
    [SerializeField] private float verticalPanelHeight;

    [SerializeField] private bool onlyVerticalResize;
    [SerializeField] private bool stretchedPanel;

    private const float ULTRA_WIDE_MIN_RATIO = 2.33f;       // 21:9 (2560x1080, 3440x1440)
    private const float SUPER_ULTRA_WIDE_MIN_RATIO = 3.2f;  // 32:9 (5120x1440, 3840x1080) = 3.56

    private RectTransform rt;
    void Start() {
        rt = GetComponent<RectTransform>();

        float aspectRatio = (float)Screen.width / Screen.height;
        if (SceneLoader.Instance.IsSteamDeck()) return;

        if (aspectRatio < ULTRA_WIDE_MIN_RATIO) return;

        float offsetMinX = ultraWidePanelOffsetMinX;
        float offsetMinY = ultraWidePanelOffsetMinY;
        float offsetMaxX = ultraWidePanelOffsetMaxX;
        float offsetMaxY = ultraWidePanelOffsetMaxY;
        float posX = ultraWidePanelPosX;
        float posY = ultraWidePanelPosY;
        float width = ultraWidePanelWidth;
        float height = ultraWidePanelHeight;

        if (aspectRatio >= SUPER_ULTRA_WIDE_MIN_RATIO && useSuperUltraWideValues) {
            offsetMinX = superUltraWidePanelOffsetMinX;
            offsetMinY = superUltraWidePanelOffsetMinY;
            offsetMaxX = superUltraWidePanelOffsetMaxX;
            offsetMaxY = superUltraWidePanelOffsetMaxY;
            posX = superUltraWidePanelPosX;
            posY = superUltraWidePanelPosY;
            width = superUltraWidePanelWidth;
            height = superUltraWidePanelHeight;
        }

        if (stretchedPanel) {

            if (onlyVerticalResize) {
                rt.offsetMin = new Vector2(rt.offsetMin.x, offsetMinY);
                rt.offsetMax = new Vector2(rt.offsetMax.x, offsetMaxY);
            }
            else {
                rt.offsetMin = new Vector2(offsetMinX, offsetMinY);
                rt.offsetMax = new Vector2(offsetMaxX, offsetMaxY);
            }
        }
        else {
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(posX, posY);
        }
    }
}