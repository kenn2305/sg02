using System;
using System.Collections;
using UnityEngine;

public class LevelTransition
{
    private const float ShortestSpin = 1f, Admire = 1.2f;

    private readonly MonoBehaviour host;
    private readonly TargetBoard board;
    private readonly ToyBurst burst;
    private readonly ILevelRequests client;
    private readonly Action closePad, failed;
    private bool arrived;

    public bool Running { get; private set; }

    public LevelTransition(MonoBehaviour host, TargetBoard board, ToyBurst burst, ILevelRequests client, Action closePad, Action failed)
    {
        this.host = host;
        this.board = board;
        this.burst = burst;
        this.client = client;
        this.closePad = closePad;
        this.failed = failed;
        board.ShopReroll = BuyReroll;
        board.Cards = client;
    }

    private void BuyReroll()
    {
        var s = client.State;
        bool bought = !client.Waiting && s.CanPay(s.ShopPrice) && client.ShopReroll();
        board.ShopPoke(bought);
    }

    private void ShowShopInfo() => board.ShopInfo(client.State);

    public void LevelArrived() => arrived = true;

    public bool ShopOpen => Running && board.ShopWaiting;

    public void ClickShop(UnityEngine.Vector2 screen) => board.ShopClick(screen);

    public void Start(Func<bool> request, float delay, bool shop = false)
    {
        if (!Running) host.StartCoroutine(Run(request, delay, shop && board.HasShop));
    }

    private IEnumerator Run(Func<bool> request, float delay, bool shop)
    {
        Running = true;
        closePad();
        yield return new WaitForSeconds(delay);
        yield return board.ZoomIn();

        if (shop)
        {
            ShowShopInfo();
            yield return board.EnterShop();
            yield return board.LeaveShop(ShowShopInfo);
        }

        board.StartSpin();
        arrived = false;
        float since = Time.time;
        bool asked = request();
        if (shop)
        {
            yield return new WaitForSeconds(0.25f);
            board.ReleaseShopFace();
        }
        while (asked && !arrived && client.Waiting) yield return null;

        if (!arrived)
        {
            board.CancelSpin();
            board.ReleaseShopFace();
            yield return board.ZoomOut();
            Running = false;
            failed();
            yield break;
        }

        while (Time.time - since < ShortestSpin) yield return null;
        yield return board.SpinTo(client.State.Target);
        burst.Play(board.WindowPosition, Looks.Plain);
        yield return new WaitForSeconds(Admire);
        yield return board.ZoomOut();
        Running = false;
    }
}
