// Only compiled into the isolated test DLL. A TIP not registered with Windows
// cannot subscribe to ITfKeystrokeMgr. Instantiate its public language-bar
// button directly and use a real client/server connection in the test namespace.
#include "stdafx.h"
#include "WeaselTSF.h"
#include "LanguageBar.h"
#include "ResponseParser.h"

// Request the session's actual Rime mode, rather than trusting the optimistic
// icon state. Key 0 is the same no-text status query used on thread focus.
static bool mode(WeaselTSF* tip, weasel::Status& status) {
    auto& client = tip->FixtureClient();
    client.ProcessKeyEvent(0);
    weasel::ResponseParser parser(nullptr, nullptr, &status);
    return client.GetResponseData(std::ref(parser));
}

STDAPI FixtureButton(ITfLangBarItemButton** output) {
    static weasel::UIStyle style;
    CComPtr<WeaselTSF> tip;
    tip.Attach(new WeaselTSF());
    if (!tip->_EnsureServerConnected())
        return E_FAIL;
    CComPtr<CLangBarItemButton> button;
    button.Attach(new CLangBarItemButton(tip, GUID_LBI_INPUTMODE, style));
    weasel::Status status;
    if (!mode(tip, status)) return E_FAIL;
    button->UpdateWeaselStatus(status);
    const bool initial = status.ascii_mode;
    for (bool expected : {!initial, initial}) {
        POINT pt = {};
        RECT area = {};
        if (button->OnClick(TF_LBI_CLK_LEFT, pt, &area) != S_OK) return E_FAIL;
        if (!mode(tip, status) || status.ascii_mode != expected) return E_UNEXPECTED;
        CComBSTR hint;
        if (FAILED(button->GetTooltipString(&hint)) || !hint ||
            !wcsstr(hint, expected ? L"英文\n左键切换中文" : L"中文\n左键切换英文"))
            return E_FAIL;
    }
    *output = button.Detach();
    return S_OK;
}
