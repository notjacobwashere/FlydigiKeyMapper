#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.Gaming.Input.h>
#include <winrt/Windows.Gaming.Input.Custom.h>
#include <Windows.h>
#undef SendMessage
#include <algorithm>
#include <chrono>
#include <condition_variable>
#include <mutex>
#include <vector>

using namespace winrt;
using namespace Windows::Foundation;
using namespace Windows::Gaming::Input;
using namespace Windows::Gaming::Input::Custom;

namespace {
constexpr uint16_t VaderVendor = 0x37d7;
constexpr uint16_t VaderProduct = 0x2801;
constexpr uint8_t VendorMessage = 0x0f;

struct Controller : implements<Controller, IGameController, IGameControllerInputSink, IGipGameControllerInputSink> {
    event_token HeadsetConnected(TypedEventHandler<IGameController, Windows::Gaming::Input::Headset> const&) { return {}; }
    void HeadsetConnected(event_token) noexcept {}
    event_token HeadsetDisconnected(TypedEventHandler<IGameController, Windows::Gaming::Input::Headset> const&) { return {}; }
    void HeadsetDisconnected(event_token) noexcept {}
    event_token UserChanged(TypedEventHandler<IGameController, Windows::System::UserChangedEventArgs> const&) { return {}; }
    void UserChanged(event_token) noexcept {}
    Windows::Gaming::Input::Headset Headset() { return nullptr; }
    bool IsWireless() { return false; }
    Windows::System::User User() { return nullptr; }
    void OnInputResumed(uint64_t) noexcept {}
    void OnInputSuspended(uint64_t) noexcept {}
    void OnKeyReceived(uint64_t, uint8_t, bool) noexcept {}
    void OnMessageReceived(uint64_t, GipMessageClass, uint8_t, uint8_t, array_view<uint8_t const>) noexcept {}
};

struct Factory : implements<Factory, ICustomGameControllerFactory> {
    std::mutex mutex;
    std::condition_variable changed;
    std::vector<IGameControllerProvider> providers;

    IInspectable CreateGameController(IGameControllerProvider const& provider) {
        if (provider.HardwareVendorId() != VaderVendor || provider.HardwareProductId() != VaderProduct ||
            !provider.try_as<IGipGameControllerProvider>())
            return nullptr;
        auto controller = make<Controller>();
        {
            std::lock_guard lock(mutex);
            if (std::find(providers.begin(), providers.end(), provider) == providers.end())
                providers.push_back(provider);
        }
        changed.notify_all();
        return controller;
    }

    void OnGameControllerAdded(IGameController const&) noexcept {}
    void OnGameControllerRemoved(IGameController const&) noexcept {}

    IGameControllerProvider WaitForDevice() {
        std::unique_lock lock(mutex);
        auto deadline = std::chrono::steady_clock::now() + std::chrono::seconds(3);
        do {
            IGameControllerProvider selected{nullptr};
            for (auto const& provider : providers) {
                bool connected = false;
                try { connected = provider.IsConnected(); }
                catch (hresult_error const&) {}
                if (!connected) continue;
                if (selected) throw_hresult(HRESULT_FROM_WIN32(ERROR_MORE_DATA));
                selected = provider;
            }
            if (selected) return selected;
            changed.wait_for(lock, std::chrono::milliseconds(200));
        } while (std::chrono::steady_clock::now() < deadline);
        throw_hresult(HRESULT_FROM_WIN32(ERROR_DEVICE_NOT_CONNECTED));

    }
};

struct Apartment {
    Apartment() { init_apartment(apartment_type::multi_threaded); }
    ~Apartment() { uninit_apartment(); }
};

// Keep the worker process's MTA alive between managed asynchronous calls.
struct Registration {
    CO_MTA_USAGE_COOKIE cookie{};
    com_ptr<Factory> factory;
    bool registered = false;

    void Initialize() {
        if (!cookie) check_hresult(CoIncrementMTAUsage(&cookie));
        if (!registered) {
            factory = make_self<Factory>();
            GameControllerFactoryManager::RegisterCustomFactoryForHardwareId(
                factory.as<ICustomGameControllerFactory>(), VaderVendor, VaderProduct);
            registered = true;
        }
        (void)RawGameController::RawGameControllers();
    }
};
Registration registration;
IGameControllerProvider controller{nullptr};
}

extern "C" __declspec(dllexport) HRESULT DirectOpen() noexcept {
    try {
        Apartment apartment;
        controller = nullptr;
        registration.Initialize();
        controller = registration.factory->WaitForDevice();
        return S_OK;
    }
    catch (...) { return to_hresult(); }
}

extern "C" __declspec(dllexport) HRESULT DirectSend(uint8_t command) noexcept {
    if (command != 0x16 && command != 0x85 && command != 0x18) return E_INVALIDARG;
    try {
        Apartment apartment;
        if (!controller || !controller.IsConnected())
            return HRESULT_FROM_WIN32(ERROR_DEVICE_NOT_CONNECTED);
        const uint8_t payload[10]{0x5a, command, 8};
        controller.as<IGipGameControllerProvider>().SendMessage(GipMessageClass::Command, VendorMessage, payload);
        return S_OK;
    }
    catch (...) { return to_hresult(); }
}

extern "C" __declspec(dllexport) void DirectClose() noexcept {
    try {
        Apartment apartment;
        controller = nullptr;
    }
    catch (...) {}
}
