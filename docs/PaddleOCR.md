# PaddleOCR-VL 1.8 compatibility review

Checked on 14 December 2026. The [official model card](https://huggingface.co/PaddlePaddle/PaddleOCR-VL-1.8) identifies PaddlePaddle/PaddleOCR-VL-1.8 under Apache-2.0. The [release article](https://huggingface.co/blog/PaddlePaddle/paddleocr-vl-18-higher-accuracy-faster-inference-b) describes the layout and recognition stages.

The published Docker instructions use Linux x86-64, Docker, NVIDIA Container Toolkit and an NVIDIA GPU. The examples use PaddleOCR 3.8 images and include vLLM 0.19.0. The reported A100 80 GB test hardware is not a stated minimum. The model license does not establish the terms of every dependency or container.

Native Windows 11 with integrated AMD Radeon does not match this documented path. Native CPU and AMD acceleration remain unverified. Do not offer inference on this machine until a compatible backend is validated for this exact checkpoint. No model weights were fetched. No substitute or background server was installed. The IPC contract reports an unverified runtime and reserves probe, installation, load, extraction, progress, failure, cancellation, unload and removal operations.
