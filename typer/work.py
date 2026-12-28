import os
import random
import threading
import time
import tkinter as tk
import keyboard
import pyautogui

# ================= CONFIGURATION =================
SOURCE_FILE = "draft.gd"          # File to read content from
START_DELAY = 5                   # Initial countdown (5, 4, 3, 2, 1)
RESUME_DELAY = 3                  # Resume countdown after pause (3, 2, 1)
PAUSE_KEY = "f8"                  # Global hotkey to toggle pause/resume

# Typing cadence (~70 WPM: ~0.17s average per character)
CHAR_DELAY_MIN = 0.13
CHAR_DELAY_MAX = 0.21
LINE_DELAY_MIN = 0.35
LINE_DELAY_MAX = 0.70

# Human typo & pause behavior
TYPO_CHANCE = 0.05                # 5% chance per letter to make a typo
MULTI_CHAR_TYPO_CHANCE = 0.30     # 30% of typos keep typing 1-2 extra letters before noticing
THINK_PAUSE_CHANCE = 0.02         # 2% chance to pause and "think" mid-line
THINK_PAUSE_MIN = 2.5
THINK_PAUSE_MAX = 6.0
# =================================================

# Adjacent QWERTY keys for realistic finger slips
ADJACENT_KEYS = {
    'a': 'qwsz', 'b': 'vghn', 'c': 'xdfv', 'd': 'serfcx', 'e': 'wsdr',
    'f': 'drtgvc', 'g': 'ftyhbv', 'h': 'gyujnb', 'i': 'ujko', 'j': 'huikmn',
    'k': 'jiolm', 'l': 'kop', 'm': 'njk', 'n': 'bhjm', 'o': 'iklp',
    'p': 'ol', 'q': 'wa', 'r': 'edft', 's': 'awedxz', 't': 'rfgy',
    'u': 'yhji', 'v': 'cfgb', 'w': 'qase', 'x': 'zsdc', 'y': 'tghu',
    'z': 'asx'
}

pyautogui.PAUSE = 0
pyautogui.FAILSAFE = False


def release_stuck_modifiers():
    """Releases modifier keys so Windows doesn't treat 'l' as Win+L."""
    for key in ('winleft', 'winright', 'ctrl', 'alt', 'shift'):
        pyautogui.keyUp(key)


def get_typo_char(char: str) -> str:
    lower = char.lower()
    if lower in ADJACENT_KEYS:
        typo = random.choice(ADJACENT_KEYS[lower])
        return typo.upper() if char.isupper() else typo
    return random.choice("asdfghjkl")


class TyperOverlayApp:
    def __init__(self, code: str):
        self.code = code
        self.total_chars = len(code)
        self.typed_chars = 0

        self.is_paused = False
        self.stop_requested = False
        self.needs_resume_countdown = False
        self.is_finished = False

        # --- Build Small Always-On-Top Floating UI ---
        self.root = tk.Tk()
        self.root.title("Typer")
        self.root.geometry("250x110+40+40")
        self.root.attributes("-topmost", True)
        self.root.resizable(False, False)
        self.root.configure(bg="#1e1e1e")
        self.root.protocol("WM_DELETE_WINDOW", self.on_close)

        # Status text (what it's currently doing)
        self.status_var = tk.StringVar(value="Starting...")
        self.status_label = tk.Label(
            self.root,
            textvariable=self.status_var,
            fg="#e6e6e6",
            bg="#1e1e1e",
            font=("Segoe UI", 10, "bold"),
            anchor="w",
        )
        self.status_label.pack(fill="x", padx=12, pady=(10, 2))

        # Progress text
        self.progress_var = tk.StringVar(value=f"0 / {self.total_chars} chars (0%)")
        self.progress_label = tk.Label(
            self.root,
            textvariable=self.progress_var,
            fg="#9e9e9e",
            bg="#1e1e1e",
            font=("Segoe UI", 8),
            anchor="w",
        )
        self.progress_label.pack(fill="x", padx=12, pady=(0, 8))

        # Play / Pause button
        self.btn_var = tk.StringVar(value=f"Pause  ({PAUSE_KEY})")
        self.toggle_btn = tk.Button(
            self.root,
            textvariable=self.btn_var,
            command=self.toggle_pause,
            bg="#d9534f",
            fg="white",
            activebackground="#c9302c",
            activeforeground="white",
            font=("Segoe UI", 9, "bold"),
            relief="flat",
            cursor="hand2",
            pady=4,
        )
        self.toggle_btn.pack(fill="x", padx=12, pady=(0, 10))

        # Global hotkey for pause/resume
        keyboard.on_press_key(PAUSE_KEY, lambda e: self.root.after(0, self.toggle_pause), suppress=True)

        # Start typing worker in a background thread
        self.worker = threading.Thread(target=self.run_typer, daemon=True)
        self.worker.start()

    def set_status(self, text: str):
        self.root.after(0, self.status_var.set, text)

    def update_progress(self, count: int):
        self.typed_chars = count
        pct = int((count / max(1, self.total_chars)) * 100)
        self.root.after(0, self.progress_var.set, f"{count} / {self.total_chars} chars ({pct}%)")

    def toggle_pause(self):
        if self.is_finished or self.stop_requested:
            return

        if not self.is_paused:
            self.is_paused = True
            self.needs_resume_countdown = False
            self.btn_var.set(f"Play  ({PAUSE_KEY})")
            self.toggle_btn.configure(bg="#28a745", activebackground="#218838")
            self.set_status("Paused")
        else:
            self.is_paused = False
            self.needs_resume_countdown = True
            self.btn_var.set(f"Pause  ({PAUSE_KEY})")
            self.toggle_btn.configure(bg="#d9534f", activebackground="#c9302c")

    def countdown(self, seconds: int, label_prefix: str):
        for sec in range(seconds, 0, -1):
            if self.stop_requested or self.is_paused:
                return False
            self.set_status(f"{label_prefix} {sec}...")
            # Sleep in tiny chunks so pausing during countdown reacts immediately
            end = time.time() + 1.0
            while time.time() < end:
                if self.stop_requested or self.is_paused:
                    return False
                time.sleep(0.05)
        return True

    def wait_if_paused(self):
        while (self.is_paused or self.needs_resume_countdown) and not self.stop_requested:
            if self.is_paused:
                time.sleep(0.05)
                continue

            # User clicked Play -> run 3, 2, 1 countdown
            if self.needs_resume_countdown:
                self.needs_resume_countdown = False
                completed = self.countdown(RESUME_DELAY, "Resuming in")
                if not completed:
                    # User paused again during the 3-2-1 countdown
                    continue
                release_stuck_modifiers()
                self.set_status("Typing...")

    def smart_sleep(self, duration: float):
        end_time = time.time() + duration
        while time.time() < end_time and not self.stop_requested:
            self.wait_if_paused()
            time.sleep(min(0.05, max(0.0, end_time - time.time())))

    def run_typer(self):
        try:
            # Initial 5-4-3-2-1 countdown
            while not self.stop_requested:
                if self.is_paused:
                    self.wait_if_paused()
                    break
                if self.countdown(START_DELAY, "Starting in"):
                    break

            if self.stop_requested:
                return

            release_stuck_modifiers()
            self.set_status("Typing...")

            lines = self.code.splitlines()
            done_chars = 0

            for line_idx, line in enumerate(lines):
                if self.stop_requested:
                    return

                clean_line = line.lstrip('\t ') if line_idx > 0 else line
                i = 0

                while i < len(clean_line) and not self.stop_requested:
                    self.wait_if_paused()
                    if self.stop_requested:
                        return

                    char = clean_line[i]

                    # 1. Occasional "thinking" pause
                    if random.random() < THINK_PAUSE_CHANCE:
                        self.set_status("Thinking pause...")
                        self.smart_sleep(random.uniform(THINK_PAUSE_MIN, THINK_PAUSE_MAX))
                        self.set_status("Typing...")

                    # 2. Intentional typo + realistic correction
                    if char.isalpha() and random.random() < TYPO_CHANCE:
                        self.set_status("Fixing typo...")
                        wrong_char = get_typo_char(char)
                        pyautogui.write(wrong_char)
                        self.smart_sleep(random.uniform(CHAR_DELAY_MIN, CHAR_DELAY_MAX))

                        extra_chars = 0
                        if random.random() < MULTI_CHAR_TYPO_CHANCE and i + 1 < len(clean_line):
                            extra_chars = random.randint(1, min(2, len(clean_line) - i - 1))
                            for k in range(1, extra_chars + 1):
                                self.wait_if_paused()
                                pyautogui.write(clean_line[i + k])
                                self.smart_sleep(random.uniform(CHAR_DELAY_MIN, CHAR_DELAY_MAX))

                        self.smart_sleep(random.uniform(0.70, 1.60))

                        for _ in range(extra_chars + 1):
                            self.wait_if_paused()
                            pyautogui.press('backspace')
                            self.smart_sleep(random.uniform(0.35, 0.65))

                        self.smart_sleep(random.uniform(0.40, 0.85))
                        self.set_status("Typing...")

                    # 3. Type actual character
                    self.wait_if_paused()
                    pyautogui.write(char)
                    done_chars += 1
                    self.update_progress(done_chars)

                    if char in (' ', '(', ')', ':', '.', ',', '='):
                        self.smart_sleep(random.uniform(CHAR_DELAY_MAX, CHAR_DELAY_MAX + 0.35))
                    else:
                        self.smart_sleep(random.uniform(CHAR_DELAY_MIN, CHAR_DELAY_MAX))

                    i += 1

                if line_idx < len(lines) - 1 and not self.stop_requested:
                    self.wait_if_paused()
                    self.set_status("New line...")
                    pyautogui.press('enter')
                    done_chars += 1
                    self.update_progress(done_chars)
                    self.smart_sleep(random.uniform(LINE_DELAY_MIN, LINE_DELAY_MAX))
                    self.set_status("Typing...")

            if not self.stop_requested:
                self.is_finished = True
                self.set_status("Finished!")
                self.root.after(0, self.btn_var.set, "Done")
                self.root.after(0, lambda: self.toggle_btn.configure(state="disabled", bg="#555555"))
        finally:
            release_stuck_modifiers()

    def on_close(self):
        self.stop_requested = True
        release_stuck_modifiers()
        keyboard.unhook_all()
        self.root.destroy()

    def run(self):
        self.root.mainloop()


def main():
    if not os.path.exists(SOURCE_FILE):
        print(f"Error: '{SOURCE_FILE}' not found in the current directory.")
        return

    with open(SOURCE_FILE, "r", encoding="utf-8") as f:
        code = f.read()

    if not code.strip():
        print(f"Error: '{SOURCE_FILE}' is empty.")
        return

    app = TyperOverlayApp(code)
    app.run()


if __name__ == "__main__":
    main()
