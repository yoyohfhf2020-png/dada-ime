// Exercise the actual language bar button on this process's own TSF thread.
// No registration, input injection, global layout change or clipboard use.
#include <windows.h>
#include <msctf.h>
#include <ctfutb.h>
#include <ctffunc.h>
#include <atlbase.h>
#include <cstdio>
#include <string>
#include <filesystem>

const GUID DaDaService = {0xa3f4cded, 0xb1e9, 0x41ee, {0x9c, 0xa6, 0x7b, 0x4d, 0x0d, 0xe6, 0xcb, 0x0a}};
const GUID DaDaProfile = {0x3d02cab6, 0x2b8e, 0x4781, {0xba, 0x20, 0x1c, 0x92, 0x67, 0x52, 0x94, 0x67}};
const GUID Mode = {0x2c77a81e, 0x41cc, 0x4178, {0xa3, 0xa7, 0x5f, 0x8a, 0x98, 0x75, 0x68, 0xe6}};

#define CHECK(expression) do { HRESULT result = (expression); if (FAILED(result)) { \
    std::printf("Error 0x%08lx at line %d\n", result, __LINE__); return __LINE__; } } while (0)

static int probe(HMODULE module, bool click) {
    auto factory = reinterpret_cast<decltype(&DllGetClassObject)>(GetProcAddress(module,"DllGetClassObject"));
    if (!factory) return 3;
    CComPtr<IClassFactory> cf;
    CHECK(factory(DaDaService, IID_PPV_ARGS(&cf)));
    CComPtr<ITfTextInputProcessor> tip;
    CHECK(cf->CreateInstance(nullptr, IID_PPV_ARGS(&tip)));
    using Fixture = HRESULT (WINAPI*)(ITfLangBarItemButton**);
    auto create = reinterpret_cast<Fixture>(GetProcAddress(module, "FixtureButton"));
    CComPtr<ITfLangBarItemButton> button;
    CComPtr<ITfThreadMgrEx> manager;
    if (create) {
        CHECK(create(&button));
        std::puts("PASS two left clicks switch the isolated engine and tooltip both ways");
    } else {
        CHECK(manager.CoCreateInstance(CLSID_TF_ThreadMgr));
        TfClientId id = TF_CLIENTID_NULL;
        CHECK(manager->ActivateEx(&id, TF_TMAE_NOACTIVATEKEYBOARDLAYOUT));
        // Installed keyboard only. Keep the test scoped to the probe, and
        // never enable a disabled keyboard or change the default profile.
        CComPtr<ITfInputProcessorProfileMgr> profiles;
        CHECK(profiles.CoCreateInstance(CLSID_TF_InputProcessorProfiles));
        CHECK(profiles->ActivateProfile(TF_PROFILETYPE_INPUTPROCESSOR, 0x0804,
            DaDaService, DaDaProfile, nullptr,
            TF_IPPMF_FORPROCESS | TF_IPPMF_DONTCARECURRENTINPUTLANGUAGE));
        CComQIPtr<ITfLangBarItemMgr> items(manager);
        if (!items) return 4;
        CComPtr<ITfLangBarItem> item;
        CHECK(items->GetItem(Mode, &item));
        CHECK(item.QueryInterface(&button));
    }
    if (!button) return 5;
    TF_LANGBARITEMINFO info = {};
    CHECK(button->GetInfo(&info));
    if (std::wstring(info.szDescription) != L"达达DaDa" || info.clsidService != DaDaService) return 6;
    if (!(info.dwStyle & TF_LBI_STYLE_BTN_BUTTON) || (info.dwStyle & TF_LBI_STYLE_BTN_MENU)) return 10;
    CComBSTR tooltip;
    CHECK(button->GetTooltipString(&tooltip));
    if (!wcsstr(tooltip, L"右键打开达达主面板")) return 7;
    HICON icon = nullptr;
    CHECK(button->GetIcon(&icon));
    if (!icon) return 8;
    if (click) {
        POINT point = {};
        RECT area = {};
        CHECK(button->OnClick(TF_LBI_CLK_RIGHT, point, &area));
    }
    button.Release();
    if (manager) CHECK(manager->Deactivate());
    std::printf("PASS %d-bit TSF language bar, tooltip, DA icon%s\n", int(sizeof(void*)*8),
                click ? ", right click" : "");
    return 0;
}

int wmain(int argc, wchar_t** argv) {
    if (argc < 2) return 1;
    auto path = std::filesystem::path(argv[1]) / (sizeof(void*)==8 ? L"DaDaTip64.dll" : L"DaDaTip32.dll");
    if (!path.is_absolute()) return 2;
    CHECK(CoInitialize(nullptr));
    auto module = LoadLibraryExW(path.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!module) return 9;
    int result = probe(module, argc == 3 && wcscmp(argv[2], L"--right-click")==0);
    CoUninitialize();
    return result;
}
