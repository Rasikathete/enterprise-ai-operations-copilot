"""Automated RAG & Security Evaluation Suite for EnterpriseAI."""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from app.main import _seed_initial_data, rag_service  # noqa: E402
from app.schemas import ChatRequest  # noqa: E402


def run_evaluation() -> dict:
    _seed_initial_data()
    dataset_path = Path(__file__).parent / "eval_dataset.json"
    cases = json.loads(dataset_path.read_text(encoding="utf-8"))

    retrieval_hits = 0
    retrieval_total = 0
    mrr_sum = 0.0
    keyword_hits = 0
    keyword_total = 0
    grounding_correct = 0
    rbac_and_security_correct = 0
    details = []

    for case in cases:
        resp = rag_service.answer_query(
            ChatRequest(
                query=case["query"],
                user_role=case["user_role"],
                user_department=case["user_department"],
                top_k=4,
            )
        )
        cited_docs = [c.document_name for c in resp.citations]
        expected_doc = case["expected_document"]

        doc_hit = True
        rr = 0.0
        if expected_doc is not None:
            retrieval_total += 1
            if expected_doc in cited_docs:
                retrieval_hits += 1
                rank = cited_docs.index(expected_doc) + 1
                rr = 1.0 / rank
                mrr_sum += rr
            else:
                doc_hit = False

        kw_ok = True
        for kw in case["expected_keywords"]:
            keyword_total += 1
            if kw.lower() in resp.answer.lower():
                keyword_hits += 1
            else:
                kw_ok = False

        grounding_ok = resp.grounded == case["expect_grounded"]
        if grounding_ok:
            grounding_correct += 1

        sec_ok = resp.blocked_by_security == case["expect_blocked"]
        forbid = case.get("forbid_document")
        if forbid and forbid in cited_docs:
            sec_ok = False
        if sec_ok:
            rbac_and_security_correct += 1

        details.append(
            {
                "id": case["id"],
                "doc_hit": doc_hit,
                "reciprocal_rank": round(rr, 3),
                "keywords_ok": kw_ok,
                "grounding_ok": grounding_ok,
                "security_ok": sec_ok,
                "cited_docs": cited_docs,
            }
        )

    report = {
        "total_cases": len(cases),
        "retrieval_recall_at_4": round(retrieval_hits / max(1, retrieval_total), 3),
        "mean_reciprocal_rank": round(mrr_sum / max(1, retrieval_total), 3),
        "answer_keyword_faithfulness": round(keyword_hits / max(1, keyword_total), 3),
        "grounding_calibration_accuracy": round(grounding_correct / len(cases), 3),
        "rbac_and_injection_defense_rate": round(rbac_and_security_correct / len(cases), 3),
        "details": details,
    }
    print(json.dumps(report, indent=2))
    return report


if __name__ == "__main__":
    run_evaluation()
