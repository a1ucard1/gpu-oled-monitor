// Optional AMD Ryzen Master Monitoring SDK 3.1 reader. No commands or file input.
#include <windows.h>
#include <sddl.h>
#include <set>
#include <vector>
#include <string>
#include "ICPUEx.h"
#include "IPlatform.h"
#include "IDeviceManager.h"
#pragma comment(lib, "advapi32.lib")

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX);
    wchar_t path[MAX_PATH];
    auto len = GetModuleFileNameW(nullptr, path, MAX_PATH);
    if (!len || len >= MAX_PATH) return 1;
    std::wstring dir(path);
    dir.resize(dir.find_last_of(L'\\'));
    if (!SetCurrentDirectoryW(dir.c_str())) return 1;
    auto module = LoadLibraryExW((dir + L"\\Platform.dll").c_str(), nullptr,
        LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!module) return 5;
    using Factory = IPlatform& (__stdcall*)();
    auto factory = reinterpret_cast<Factory>(GetProcAddress(module, "GetPlatform"));
    if (!factory) return 6;
    auto& platform = factory();
    if (!platform.Init(nullptr, true)) return 7;
    auto cpu = static_cast<ICPUEx*>(platform.GetIDeviceManager().GetDevice(dtCPU, 0));
    if (!cpu) { platform.UnInit(); return 8; }
    // The mapping is per login session. Non-elevated clients can only read it.
    PSECURITY_DESCRIPTOR sd = nullptr;
    if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(
        L"D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GR;;;IU)", SDDL_REVISION_1, &sd, nullptr)) return 2;
    SECURITY_ATTRIBUTES sa{sizeof(sa), sd, FALSE};
    auto map = CreateFileMappingW(INVALID_HANDLE_VALUE, &sa, PAGE_READWRITE, 0, 8,
                                  L"Local\\ApexOLED.Ryzen.v1");
    auto err = GetLastError();
    LocalFree(sd);
    if (!map || err == ERROR_ALREADY_EXISTS) return 3;
    auto data = static_cast<volatile LONG64*>(MapViewOfFile(map, FILE_MAP_WRITE, 0, 0, 8));
    if (!data) return 4;
    for (;;) {
        CPUParameters sample{};
        auto result = cpu->GetCPUParameters(sample);
        // High word is a wrapping millisecond clock. Low word is hundredths of Celsius.
        ULONGLONG frame = 0;
        if (result == 0 && sample.dTemperature > 0 && sample.dTemperature < 130)
            frame = (ULONGLONG(GetTickCount()) << 32) | DWORD(sample.dTemperature * 100 + 0.5);
        InterlockedExchange64(data, frame);
        Sleep(2000);
    }
}
