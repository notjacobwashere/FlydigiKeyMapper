#include <windows.h>
#include <wrl/client.h>
#include <GameInput.h>
#include <mutex>

using namespace GameInput::v4;
using Microsoft::WRL::ComPtr;

namespace {
constexpr UINT16 VaderVendor = 0x37d7;
constexpr UINT16 VaderProduct = 0x2801;
constexpr UINT32 VendorMessage = 0x0f;
constexpr size_t PayloadSize = 10;

ComPtr<IGameInput> input;
ComPtr<IGameInputDevice> controller;

struct Match {
    std::mutex mutex;
    ComPtr<IGameInputDevice> device;
    bool ambiguous = false;
};

void CALLBACK OnDevice(GameInputCallbackToken, void* context,
                       GameInputDeviceEvent event, IGameInputDevice* device) {
    if (event != GameInputDeviceEventConnected ||
        device->GetVendorId() != VaderVendor || device->GetProductId() != VaderProduct)
        return;

    auto& match = *static_cast<Match*>(context);
    std::lock_guard lock(match.mutex);
    if (match.device && match.device.Get() != device)
        match.ambiguous = true;
    else
        match.device = device;
}
}

extern "C" __declspec(dllexport) HRESULT DirectOpen() {
    controller.Reset();
    if (!input) {
        HRESULT result = GameInputCreate(input.GetAddressOf());
        if (FAILED(result)) return result;
    }

    Match match;
    GameInputCallbackToken token{};
    HRESULT result = input->RegisterDeviceCallback(nullptr, GameInputKindGamepad,
        &match, OnDevice, &token);
    if (FAILED(result)) return result;

    // v4 delivers its initial device enumeration asynchronously.
    Sleep(750);
    input->UnregisterCallback(token);

    if (match.ambiguous) return HRESULT_FROM_WIN32(ERROR_MORE_DATA);
    if (!match.device || !match.device->IsConnected())
        return HRESULT_FROM_WIN32(ERROR_DEVICE_NOT_CONNECTED);

    controller = match.device;
    return S_OK;
}

extern "C" __declspec(dllexport) HRESULT DirectSend(UINT8 command) {
    if (command != 0x16 && command != 0x85 && command != 0x18) return E_INVALIDARG;
    if (!controller || !controller->IsConnected())
        return HRESULT_FROM_WIN32(ERROR_DEVICE_NOT_CONNECTED);

    ComPtr<IGameInputRawDeviceReport> report;
    HRESULT result = controller->CreateRawDeviceReport(VendorMessage, GameInputRawOutputReport,
        report.GetAddressOf());
    if (FAILED(result)) return result;

    // The GIP message ID belongs to the report metadata. The buffer is the
    // same ten-byte payload used by the Space Station 1.1.8 bridge.
    const BYTE payload[PayloadSize] = {0x5a, command, 8};
    if (!report || report->GetRawDataSize() != sizeof(payload) ||
        !report->SetRawData(sizeof(payload), payload))
        return HRESULT_FROM_WIN32(ERROR_INVALID_DATA);

    return controller->SendRawDeviceOutput(report.Get());
}

extern "C" __declspec(dllexport) void DirectClose() {
    controller.Reset();
}
