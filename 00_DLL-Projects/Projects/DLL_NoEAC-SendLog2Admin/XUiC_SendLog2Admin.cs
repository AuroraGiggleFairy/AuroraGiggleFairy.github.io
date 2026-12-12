public class XUiC_SendLog2Admin : XUiController
{
    bool buttonHandlersBound;
    XUiC_SimpleButton btnSend;
    string statusKey = SendLogSender.StatusIdle;

    public override void Init()
    {
        base.Init();
        EnsureButtonHandlers();
    }

    public override void OnOpen()
    {
        base.OnOpen();
        EnsureButtonHandlers();
        if (!SendLogSender.IsSending && statusKey == SendLogSender.StatusSending)
        {
            statusKey = SendLogSender.StatusIdle;
        }

        RefreshBindingsSelfAndChildren();
    }

    public override void Update(float _dt)
    {
        base.Update(_dt);
        string finished = SendLogSender.TakeFinishedStatus();
        if (finished != null)
        {
            statusKey = finished;
            RefreshBindingsSelfAndChildren();
        }
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        switch (bindingName)
        {
            case "sendlog_can_send":
                value = SendLogSender.IsSending ? "false" : "true";
                return true;
            case "sendlog_status":
                value = Localization.Get(statusKey);
                return true;
            default:
                return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    void EnsureButtonHandlers()
    {
        if (buttonHandlersBound)
        {
            return;
        }

        btnSend = GetChildById("btnSendLog") as XUiC_SimpleButton;
        if (btnSend == null)
        {
            return;
        }

        btnSend.OnPressed += OnSend;
        buttonHandlersBound = true;
    }

    void OnSend(XUiController _sender, int _mouseButton)
    {
        string key;
        SendLogSender.TryBeginSend(out key);
        statusKey = key;
        RefreshBindingsSelfAndChildren();
    }
}
