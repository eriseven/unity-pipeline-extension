#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <oleauto.h>
#include <UIAutomation.h>
#include <wbemidl.h>
#include <wrl/client.h>
#include <string>
#include <vector>
#include <memory>
#include <cstdint>

namespace {
using Microsoft::WRL::ComPtr;
using Element = IUIAutomationElement;
using String = std::wstring;

// No COM interface crosses the ABI. Views expire with the owning query/snapshot.
struct Text { const wchar_t* data; uint32_t length; };
Text view(const String& s) { return { s.data(), static_cast<uint32_t>(s.size()) }; }
struct Row { uint32_t size; int pid, session; Text name, path, command; };
struct Control { uint32_t size; int kind, enabled, handle; Text label, id; };
static_assert(sizeof(Row) == 64 && sizeof(Control) == 48 && sizeof(wchar_t) == 2);

void check(HRESULT hr) { if (hr != S_OK) throw FAILED(hr) ? hr : E_FAIL; }
void require(bool ok) { if (!ok) throw E_FAIL; }
template<class F> HRESULT boundary(F f) noexcept {
    try { f(); return S_OK; }
    catch (HRESULT hr) { return hr; }
    catch (const std::bad_alloc&) { return E_OUTOFMEMORY; }
    catch (...) { return E_FAIL; }
}
struct BString {
    BSTR value = nullptr;
    explicit BString(const wchar_t* text = nullptr) {
        if (text && !(value = SysAllocString(text))) throw E_OUTOFMEMORY;
    }
    BString(const BString&) = delete;
    ~BString() { SysFreeString(value); }
    String copy() const { return value ? String(value, SysStringLen(value)) : String(); }
};
struct Property {
    VARIANT v{};
    Property(IWbemClassObject* object, const wchar_t* key) {
        check(object->Get(key, 0, &v, nullptr, nullptr));
    }
    Property(const Property&) = delete;
    ~Property() { VariantClear(&v); }
    int number() const { require(v.vt == VT_I4); return v.lVal; }
    String text() const {
        if (v.vt == VT_NULL) return {};
        require(v.vt == VT_BSTR && v.bstrVal);
        return String(v.bstrVal, SysStringLen(v.bstrVal));
    }
};
struct Process { int pid, session; String name, path, command; };
struct Query { std::vector<Process> rows; };
struct Item {
    ComPtr<Element> element;
    int kind{}, enabled{}, handle{};
    String label, id;
};
struct Snapshot {
#ifdef UPE_TEST_BUTTONS
    String fault;
#endif
    HWND window;
    int pid;
    String title;
    std::vector<Item> items;
};
struct Client {
    ComPtr<IUIAutomation> uia;
    int live = 0; // Outstanding owners of per-enumeration references and strings.
};
template<class T> T* keep(Client* client, std::unique_ptr<T> object) {
    ++client->live;
    return object.release();
}
void secure(IUnknown* proxy) {
    check(CoSetProxyBlanket(proxy, RPC_C_AUTHN_WINNT, RPC_C_AUTHZ_NONE, nullptr,
        RPC_C_AUTHN_LEVEL_CALL, RPC_C_IMP_LEVEL_IMPERSONATE, nullptr, EOAC_NONE));
}
}

extern "C" HRESULT StartClient(Client** result) noexcept {
    HRESULT init = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    if (FAILED(init)) return init;
    HRESULT hr = boundary([&] {
        // Called once, in the worker only, before creating any proxies.
        check(CoInitializeSecurity(nullptr, -1, nullptr, nullptr, RPC_C_AUTHN_LEVEL_DEFAULT,
            RPC_C_IMP_LEVEL_IMPERSONATE, nullptr, EOAC_NONE, nullptr));
        auto c = std::make_unique<Client>();
        check(CoCreateInstance(__uuidof(CUIAutomation), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&c->uia)));
        *result = c.release();
    });
    if (FAILED(hr)) CoUninitialize();
    return hr;
}
extern "C" void StopClient(Client* c) noexcept { delete c; CoUninitialize(); }
extern "C" int LiveOwners(Client* c) noexcept { return c->live; }

extern "C" HRESULT QueryProcesses(Client* c, int pid, Query** result, int* count) noexcept {
    return boundary([&] {
        ComPtr<IWbemLocator> locator;
        check(CoCreateInstance(CLSID_WbemLocator, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&locator)));
        ComPtr<IWbemServices> service;
        BString space(L"ROOT\\CIMV2");
        check(locator->ConnectServer(space.value, nullptr, nullptr, nullptr,
            WBEM_FLAG_CONNECT_USE_MAX_WAIT, nullptr, nullptr, &service));
        secure(service.Get());
        String query = L"SELECT Name, ProcessId, ExecutablePath, CommandLine, SessionId FROM Win32_Process WHERE ";
        query += pid ? L"ProcessId=" + std::to_wstring(pid) : L"Name='Unity.exe'";
        BString language(L"WQL"), sql(query.c_str());
        ComPtr<IEnumWbemClassObject> cursor;
        check(service->ExecQuery(language.value, sql.value,
            WBEM_FLAG_FORWARD_ONLY | WBEM_FLAG_RETURN_IMMEDIATELY, nullptr, &cursor));
        secure(cursor.Get());
        auto data = std::make_unique<Query>();
        for (;;) {
            ULONG n = 0;
            ComPtr<IWbemClassObject> row;
            HRESULT hr = cursor->Next(6000, 1, &row, &n);
            if (hr == WBEM_S_FALSE && !n) break;
            if (hr == WBEM_S_TIMEDOUT) throw HRESULT_FROM_WIN32(ERROR_TIMEOUT);
            check(hr);
            require(n == 1 && row && data->rows.size() < 4096);
            auto get = [&](const wchar_t* name) { return Property(row.Get(), name); };
            data->rows.push_back({get(L"ProcessId").number(), get(L"SessionId").number(),
                get(L"Name").text(), get(L"ExecutablePath").text(), get(L"CommandLine").text()});
        }
        *count = static_cast<int>(data->rows.size());
        *result = keep(c, std::move(data));
    });
}
extern "C" HRESULT ReadProcess(Query* data, unsigned index, Row* row) noexcept {
    if (index >= data->rows.size() || row->size != sizeof(Row)) return E_INVALIDARG;
    const auto& p = data->rows[index];
    *row = {sizeof(Row), p.pid, p.session, view(p.name), view(p.path), view(p.command)};
    return S_OK;
}
extern "C" void ReleaseProcesses(Client* c, Query* data) noexcept { delete data; --c->live; }

namespace {
// Query the live HWNDs on both paths. UIA's enabled bit alone can describe
// a virtual element, or a child whose modal parent has been disabled.
bool eligible(const Snapshot& s, HWND button) {
    auto valid = [&](HWND hwnd) {
        DWORD owner = 0;
        if (!GetWindowThreadProcessId(hwnd, &owner)) return false;
        BOOL visible = IsWindowVisible(hwnd);
        BOOL enabled = IsWindowEnabled(hwnd);
#ifdef UPE_TEST_BUTTONS
        if (hwnd == button) {
            if (s.fault == L"foreign") owner = 0;
            if (s.fault == L"hidden") visible = FALSE;
            if (s.fault == L"disabled") enabled = FALSE;
        }
#endif
        return owner == static_cast<DWORD>(s.pid) && visible && enabled;
    };
    return button && valid(s.window) && valid(button) && IsChild(s.window, button);
}

void readItem(IUIAutomation* client, Snapshot& s, ComPtr<Element> element) {
    int pid;
    BOOL offscreen, password;
    check(element->get_CurrentProcessId(&pid));
    require(pid == s.pid);
    check(element->get_CurrentIsOffscreen(&offscreen));
    if (offscreen) return;
    check(element->get_CurrentIsPassword(&password));
    Item item;
    auto e = element.Get();
    item.element = std::move(element);
    BString name;
    if (!password) {
        CONTROLTYPEID type;
        check(e->get_CurrentControlType(&type));
        if (type == UIA_ButtonControlTypeId) {
            // Win32 title bar proxies can expose numeric automation IDs in native UIA.
            ComPtr<IUIAutomationTreeWalker> walker;
            ComPtr<Element> parent;
            check(client->get_RawViewWalker(&walker));
            check(walker->GetParentElement(e, &parent));
            require(parent != nullptr);
            CONTROLTYPEID parentType;
            check(parent->get_CurrentControlType(&parentType));
            if (parentType == UIA_TitleBarControlTypeId) return;
            BString id;
            UIA_HWND hwnd{};
            check(e->get_CurrentAutomationId(&id.value));
            check(e->get_CurrentIsEnabled(&item.enabled));
            check(e->get_CurrentNativeWindowHandle(&hwnd));
#ifdef UPE_TEST_BUTTONS
            if (s.fault == L"zero") hwnd = nullptr;
            if (s.fault == L"nonchild") hwnd = s.window;
#endif
            check(e->get_CurrentName(&name.value));
            item.kind = 1;
            item.id = id.copy();
            // The legacy managed UIA property is Int32, even on x64.
            item.handle = HandleToLong(hwnd);
            item.enabled = item.enabled && eligible(s, static_cast<HWND>(hwnd));
        } else if (type == UIA_TextControlTypeId) {
            check(e->get_CurrentName(&name.value));
            item.kind = 2;
        } else if (type == UIA_EditControlTypeId) {
            ComPtr<IUIAutomationValuePattern> value;
            check(e->GetCurrentPatternAs(UIA_ValuePatternId, IID_PPV_ARGS(&value)));
            BOOL readOnly = FALSE;
            if (value) check(value->get_CurrentIsReadOnly(&readOnly));
            if (readOnly) {
                check(value->get_CurrentValue(&name.value));
                item.kind = 2;
            }
        }
    }
    item.label = name.copy();
    s.items.push_back(std::move(item)); // kind zero blocks the whole dialog.
}
void descendants(IUIAutomation* client, Element* root, Snapshot& s) {
    const int types[] = {UIA_ButtonControlTypeId, UIA_EditControlTypeId, UIA_TextControlTypeId,
        UIA_ListControlTypeId, UIA_TreeControlTypeId, UIA_ComboBoxControlTypeId};
    ComPtr<IUIAutomationCondition> conditions[_countof(types)];
    IUIAutomationCondition* raw[_countof(types)];
    for (unsigned i = 0; i < _countof(types); ++i) {
        VARIANT v{};
        v.vt = VT_I4;
        v.lVal = types[i];
        check(client->CreatePropertyCondition(UIA_ControlTypePropertyId, v, &conditions[i]));
        raw[i] = conditions[i].Get();
    }
    ComPtr<IUIAutomationCondition> either;
    check(client->CreateOrConditionFromNativeArray(raw, _countof(types), &either));
    ComPtr<IUIAutomationElementArray> elements;
    check(root->FindAll(TreeScope_Descendants, either.Get(), &elements));
    require(elements != nullptr);
    int count;
    check(elements->get_Length(&count));
    if (count < 0 || count > 128) throw HRESULT_FROM_WIN32(ERROR_NOT_SUPPORTED);
    for (int i = 0; i < count; ++i) {
        ComPtr<Element> e;
        check(elements->GetElement(i, &e));
        require(e != nullptr);
        readItem(client, s, std::move(e));
        if (!s.items.empty() && !s.items.back().kind) break;
    }
}
}

extern "C" HRESULT OpenDialog(Client* c, HWND hwnd, int pid, int disabledOwner,
    Snapshot** result, Text* title, int* count) noexcept {
    return boundary([&] {
        ComPtr<Element> root;
        check(c->uia->ElementFromHandle(hwnd, &root));
        require(root != nullptr);
        int actual;
        check(root->get_CurrentProcessId(&actual));
        require(pid == actual);
        ComPtr<IUIAutomationWindowPattern> window;
        check(root->GetCurrentPatternAs(UIA_WindowPatternId, IID_PPV_ARGS(&window)));
        BOOL modal = FALSE;
        if (window) check(window->get_CurrentIsModal(&modal));
        if (!disabledOwner && !modal) { *result = nullptr; return; }
        auto s = std::make_unique<Snapshot>();
        s->window = hwnd;
        s->pid = pid;
        BString name;
        check(root->get_CurrentName(&name.value));
        s->title = name.copy();
#ifdef UPE_TEST_BUTTONS
        if (s->title == L"UPE Test") {
            wchar_t mode[64]{};
            DWORD length = GetEnvironmentVariableW(L"UPE_BUTTON_TEST", mode, _countof(mode));
            auto prefix = std::to_wstring(pid) + L":";
            if (length && length < _countof(mode) && String(mode).find(prefix) == 0)
                s->fault = String(mode).substr(prefix.size());
        }
#endif
        descendants(c->uia.Get(), root.Get(), *s);
        *count = static_cast<int>(s->items.size());
        *title = view(s->title);
        *result = keep(c, std::move(s));
    });
}
extern "C" HRESULT ReadControl(Snapshot* s, unsigned index, Control* item) noexcept {
    if (index >= s->items.size() || item->size != sizeof(Control)) return E_INVALIDARG;
    const auto& b = s->items[index];
    *item = {sizeof(Control), b.kind, b.enabled, b.handle, view(b.label), view(b.id)};
    return S_OK;
}
extern "C" void ReleaseSnapshot(Client* c, Snapshot* s) noexcept { delete s; --c->live; }

#ifdef UPE_ACTIONS
// The managed policy supplies a single index in the just-validated snapshot.
// entered is sticky, including on provider failure or message timeout.
extern "C" HRESULT InvokeOnce(Snapshot* s, unsigned index, int* entered) noexcept {
    *entered = 0;
    return boundary([&] {
        require(index < s->items.size());
        const auto& item = s->items[index];
        require(item.kind == 1 && item.enabled);
        auto e = item.element.Get();
        struct Availability {
            VARIANT value{};
            ~Availability() { VariantClear(&value); }
        } available;
        check(e->GetCurrentPropertyValueEx(UIA_IsInvokePatternAvailablePropertyId, TRUE, &available.value));
        require(available.value.vt == VT_BOOL);
        ComPtr<IUIAutomationInvokePattern> invoke;
        if (available.value.boolVal != VARIANT_FALSE) {
            check(e->GetCurrentPatternAs(UIA_InvokePatternId, IID_PPV_ARGS(&invoke)));
            require(invoke != nullptr);
        }
        int pid;
        BOOL enabled, offscreen, password;
        CONTROLTYPEID type;
        UIA_HWND handle;
        BString name;
        check(e->get_CurrentProcessId(&pid));
        check(e->get_CurrentControlType(&type));
        check(e->get_CurrentIsPassword(&password));
        require(pid == s->pid && type == UIA_ButtonControlTypeId && !password);
        check(e->get_CurrentName(&name.value));
        check(e->get_CurrentIsEnabled(&enabled));
        check(e->get_CurrentIsOffscreen(&offscreen));
        check(e->get_CurrentNativeWindowHandle(&handle));
        require(enabled && !offscreen && name.copy() == item.label && HandleToLong(handle) == item.handle);
        auto button = static_cast<HWND>(handle);
#ifdef UPE_TEST_BUTTONS
        if (s->fault == L"expired") button = nullptr;
        if (s->fault == L"invoke") require(invoke != nullptr);
#endif
        require(eligible(*s, button));
        if (invoke) {
            *entered = 1;
            check(invoke->Invoke());
            return;
        }
        // Only an explicit FALSE above reaches the legacy Win32 fallback.
        wchar_t cls[64]{};
        require(GetClassNameW(button, cls, _countof(cls)) && !_wcsicmp(cls, L"Button"));
        DWORD_PTR result = 0;
        require(eligible(*s, button));
        *entered = 1;
        require(SendMessageTimeoutW(button, BM_CLICK, 0, 0, SMTO_ABORTIFHUNG, 1200, &result) != 0);
    });
}
#endif
