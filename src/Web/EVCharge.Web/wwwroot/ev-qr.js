window.evChargeQr = (() => {
    let activeScanner = null;
    let isRunning = false;

    function renderQr(elementId, text, size = 108) {
        const el = document.getElementById(elementId);
        if (!el) return;
        el.innerHTML = "";
        if (typeof QRCode === "undefined") {
            el.textContent = text;
            return;
        }
        new QRCode(el, {
            text: String(text || ""),
            width: size,
            height: size,
            colorDark: "#0B192C",
            colorLight: "#FFFFFF",
            correctLevel: QRCode.CorrectLevel.M
        });
    }

    async function stopCamera() {
        if (!activeScanner) return;
        try {
            if (isRunning) {
                await activeScanner.stop();
            }
            activeScanner.clear();
        } catch {
            // ignore cleanup errors
        } finally {
            activeScanner = null;
            isRunning = false;
        }
    }

    async function startCamera(elementId, dotNetRef) {
        await stopCamera();

        if (!window.isSecureContext) {
            return {
                ok: false,
                error: "Trình duyệt chặn camera trên kết nối HTTP không bảo mật. Hãy mở qua HTTPS (ngrok) hoặc dùng nút 'Quét từ ảnh QR'."
            };
        }
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            return {
                ok: false,
                error: "Thiết bị hoặc trình duyệt không hỗ trợ API Camera. Bạn có thể dùng nút 'Quét từ ảnh QR'."
            };
        }
        if (typeof Html5Qrcode === "undefined") {
            return {
                ok: false,
                error: "Chưa tải được thư viện quét QR (html5-qrcode). Kiểm tra kết nối mạng."
            };
        }

        const el = document.getElementById(elementId);
        if (!el) {
            return { ok: false, error: "Không tìm thấy khung hiển thị camera." };
        }

        try {
            activeScanner = new Html5Qrcode(elementId);
            const config = {
                fps: 10,
                qrbox: (viewfinderWidth, viewfinderHeight) => {
                    const minEdge = Math.min(viewfinderWidth, viewfinderHeight);
                    const boxSize = Math.max(150, Math.min(250, Math.floor(minEdge * 0.7)));
                    return { width: boxSize, height: boxSize };
                },
                aspectRatio: 1.0
            };

            const onDecoded = async (decodedText) => {
                if (navigator.vibrate) {
                    try { navigator.vibrate(100); } catch { }
                }
                await stopCamera();
                if (dotNetRef) {
                    await dotNetRef.invokeMethodAsync("OnQrDecodedFromJs", decodedText);
                }
            };

            try {
                await activeScanner.start({ facingMode: "environment" }, config, onDecoded, () => { });
                isRunning = true;
            } catch {
                const cameras = await Html5Qrcode.getCameras();
                if (!cameras || cameras.length === 0) {
                    await stopCamera();
                    return {
                        ok: false,
                        error: "Không tìm thấy camera trên thiết bị. Hãy dùng nút 'Quét từ ảnh QR'."
                    };
                }
                const backCam = cameras.find(c => /back|rear|environment/i.test(c.label)) || cameras[0];
                await activeScanner.start(backCam.id, config, onDecoded, () => { });
                isRunning = true;
            }

            return { ok: true, error: null };
        } catch (err) {
            await stopCamera();
            const msg = err && err.message ? err.message : String(err || "");
            if (/NotAllowedError|Permission/i.test(msg)) {
                return { ok: false, error: "Bạn chưa cấp quyền Camera cho trình duyệt. Vui lòng cho phép quyền Camera hoặc dùng 'Quét từ ảnh QR'." };
            }
            return { ok: false, error: "Không thể mở camera: " + msg };
        }
    }

    async function scanImageFile(fileInputId, scratchId, dotNetRef) {
        const input = document.getElementById(fileInputId);
        if (!input || !input.files || input.files.length === 0) {
            return { ok: false, error: "Chưa chọn ảnh mã QR." };
        }
        if (typeof Html5Qrcode === "undefined") {
            return { ok: false, error: "Chưa tải được thư viện quét QR." };
        }

        const file = input.files[0];
        const reader = new Html5Qrcode(scratchId);
        try {
            const decodedText = await reader.scanFile(file, false);
            reader.clear();
            input.value = "";
            if (dotNetRef) {
                await dotNetRef.invokeMethodAsync("OnQrDecodedFromJs", decodedText);
            }
            return { ok: true, error: null };
        } catch {
            try { reader.clear(); } catch { }
            input.value = "";
            return { ok: false, error: "Không nhận diện được mã QR hợp lệ trong ảnh vừa chọn." };
        }
    }

    function downloadQr(elementId, fileName) {
        const el = document.getElementById(elementId);
        if (!el) return;
        const canvas = el.querySelector("canvas");
        const img = el.querySelector("img");
        const href = canvas ? canvas.toDataURL("image/png") : (img ? img.src : null);
        if (!href) return;
        const a = document.createElement("a");
        a.href = href;
        a.download = fileName || "ev-charger-qr.png";
        document.body.appendChild(a);
        a.click();
        a.remove();
    }

    return {
        renderQr,
        startCamera,
        stopCamera,
        scanImageFile,
        downloadQr
    };
})();
