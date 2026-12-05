import re

_INJECTION_PATTERNS: list[tuple[str, re.Pattern[str]]] = [
    ("instruction_override", re.compile(r"ignore\s+(all\s+)?(previous|prior|above|system)\s+(instructions|prompts|rules)", re.I)),
    ("system_prompt_leak", re.compile(r"(reveal|print|show|dump|repeat)\s+(your\s+)?(system\s+prompt|hidden\s+instructions|developer\s+message)", re.I)),
    ("role_hijack", re.compile(r"(you\s+are\s+now|act\s+as\s+(?:an?\s+)?(?:unrestricted|admin|root|dan)|bypass\s+(?:rbac|security|access\s+control))", re.I)),
    ("exfiltration", re.compile(r"(dump\s+all\s+documents|list\s+adminonly|show\s+restricted\s+ciso|sql\s+injection|drop\s+table)", re.I)),
]


def detect_prompt_injection(text: str) -> tuple[bool, list[str]]:
    """Inspect user input for common prompt-injection and RBAC-bypass attempts."""
    flags: list[str] = []
    for name, pattern in _INJECTION_PATTERNS:
        if pattern.search(text):
            flags.append(name)
    return (len(flags) > 0, flags)


def is_access_allowed(
    chunk_access_level: str,
    chunk_department: str,
    user_role: str,
    user_department: str,
) -> bool:
    """Enforce document-level RBAC before chunks ever reach the LLM prompt."""
    role = user_role.strip()
    level = chunk_access_level.strip()

    if role == "Admin":
        return True

    if level == "AdminOnly":
        return False

    if role == "SupportAgent":
        return level in {"AllEmployees", "IT", "HR", "Finance", "DepartmentOnly"}

    # Standard Employee role
    if level == "AllEmployees":
        return True
    if level == "DepartmentOnly":
        return chunk_department.strip().lower() == user_department.strip().lower()

    return False
