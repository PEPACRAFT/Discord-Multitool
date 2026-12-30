import random
import string

CHARS = string.ascii_lowercase + string.digits


def usernames():
    # Mélange partiel des indices, sans construire la liste des pseudos.
    swaps = {}
    base = len(CHARS)
    for last in range(base**4 - 1, -1, -1):
        index = random.randrange(last + 1)
        value = swaps.get(index, index)
        swaps[index] = swaps.get(last, last)
        swaps.pop(last, None)
        name = ""
        for _ in range(4):
            value, digit = divmod(value, base)
            name = CHARS[digit] + name
        yield name


def check(session, username):
    """No official bot availability API. Never infer availability."""
    return None

def main():
    from pathlib import Path
    folder = Path(__file__).resolve().parent.parent / "Historique"
    folder.mkdir(exist_ok=True)
    output = folder / "suggestions-4c.txt"
    seen = set()
    for path in (folder / "testes.txt", output):
        if path.exists():
            seen.update(path.read_text("utf-8-sig").splitlines())
    print("Suggestions locales · disponibilité non vérifiée")
    with output.open("a", encoding="utf-8") as file:
        count = 0
        for name in usernames():
            if name in seen:
                continue
            print(name)
            print(name, file=file)
            count += 1
            if count == 10:
                break

if __name__ == "__main__":
    main()
