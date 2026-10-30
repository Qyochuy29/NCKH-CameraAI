"""Optional process-local loading for an installed Windows CUDA driver loader."""
import ctypes
import os

_driver_handle = None


def prepare_cuda_driver():
    global _driver_handle
    path = os.environ.get('AI_CUDA_DRIVER_DLL')
    if os.name == 'nt' and path and _driver_handle is None:
        _driver_handle = ctypes.WinDLL(path)
