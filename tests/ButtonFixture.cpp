// Only compiled into the isolated test DLL. A TIP not registered with Windows
// cannot subscribe to ITfKeystrokeMgr. Instantiate its public language-bar
// button directly and use a real client/server connection in the test namespace.
#include "stdafx.h"
#include "WeaselTSF.h"
#include "LanguageBar.h"

STDAPI FixtureButton(ITfLangBarItemButton** output) {
    static weasel::UIStyle style;
    CComPtr<WeaselTSF> tip;
    tip.Attach(new WeaselTSF());
    if (!tip->_EnsureServerConnected())
        return E_FAIL;
    *output = new CLangBarItemButton(tip, GUID_LBI_INPUTMODE, style);
    return S_OK;
}
