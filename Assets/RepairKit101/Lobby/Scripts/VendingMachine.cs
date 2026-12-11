using UnityEngine;
using UnityEngine.Events;

public class VendingMachine : MonoBehaviour
{
    public int stock = 5;
    public float recoveryAmount = 20f;
    public float cooldown = 3f;

    public UnityEvent<float> onDispense;

    private float timer = 0f;

    void Update()
    {
        if (timer > 0f)
        {
            timer -= Time.deltaTime;
        }
    }

    public void Interact()
    {
        if (stock <= 0)
        {
            Debug.Log("Vending machine is empty!");
            return;
        }

        if (timer > 0f)
        {
            Debug.Log("Please wait before using again.");
            return;
        }

        DispenseItem();
    }

    private void DispenseItem()
    {
        onDispense.Invoke(recoveryAmount);

        stock--;
        timer = cooldown;

        Debug.Log("Items remaining: " + stock);
    }
}