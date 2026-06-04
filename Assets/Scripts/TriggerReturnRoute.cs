using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TriggerReturnRoute : MonoBehaviour
{
    [SerializeField]
    private GameObject canvas;
    [SerializeField]
    private GameObject nextTrigger;

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            canvas.SetActive(true);
            nextTrigger.SetActive(true);
        }
    }
}
