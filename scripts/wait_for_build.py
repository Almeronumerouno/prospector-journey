import os
import sys
import time

exe_path = r"C:\Users\almer\Downloads\Build\ProspectorJourney.exe"
log_path = r"C:\Users\almer\AppData\Local\Unity\Editor\Editor.log"

print("Waiting for Standalone build to complete...")
start_time = time.time()
max_wait = 600  # 10 minutes

while time.time() - start_time < max_wait:
    # Check if exe exists and is complete
    if os.path.exists(exe_path):
        size = os.path.getsize(exe_path)
        if size > 0:
            # Check if file is unlocked
            try:
                with open(exe_path, "a"):
                    pass
                print(f"SUCCESS: {exe_path} exists and is complete! Size: {size / (1024*1024):.2f} MB")
                sys.exit(0)
            except IOError:
                # Still being written
                time.sleep(2)
                continue

    # Check Editor.log for build outcome
    if os.path.exists(log_path):
        try:
            with open(log_path, "r", encoding="utf-8", errors="ignore") as f:
                content = f.read()
                if "[StandaloneBuilder] BUILD SUCCEEDED!" in content:
                    print("SUCCESS: Found [StandaloneBuilder] BUILD SUCCEEDED! in Editor.log")
                    sys.exit(0)
                if "[StandaloneBuilder] BUILD FAILED!" in content and content.count("[StandaloneBuilder] BUILD FAILED!") > 1:
                    print("ERROR: Found [StandaloneBuilder] BUILD FAILED! in Editor.log")
                    sys.exit(1)
        except Exception:
            pass

    time.sleep(3)

print("TIMEOUT: Build did not finish within wait period.")
sys.exit(1)
