using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UXF;

public class NextTrial_PathArrows : MonoBehaviour
{
    [SerializeField]
    private GameObject canvas;
    [SerializeField]
    private Image fill;
    public float timer = 3;
    public float max = 3;
    private bool triggered = false;
    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            canvas.SetActive(true);
            triggered = true;
        }
    }

    void Update()
    {
        if (triggered && timer >= 0)
        {
            timer -= Time.deltaTime;
            fill.fillAmount = timer / max;
        }
        if (triggered && timer < 0)
        {
            Session.instance.CurrentTrial.End();
            triggered = false;
        }
    }
}
