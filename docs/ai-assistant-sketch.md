# AI assistant for Editors (sketch)

Goal: help an Editor draft a decision document from a repository of PDF and DOCX files.
The Editor stays responsible: the assistant cannot submit, approve or distribute.

## Flow

1. **Ingest:** extract text from PDF and DOCX (OCR for scans). Keep the source, page, country and version.
2. **Index:** split the text into passages and store them for keyword and semantic search.
3. **Retrieve:** filter by the Editor's country *before* searching.
4. **Draft:** a language model fills a fixed template from the retrieved passages, with a citation for each claim.
5. **Check:** flag uncited claims, missing sections and conflicting sources.
6. **Review:** the Editor checks, edits and uploads the result through the existing workflow.

## Risks and controls

| Risk | Control |
|---|---|
| Invented facts | Required citations, uncited claims flagged, human review |
| Cross-country leakage | Country filter enforced by the server, not by the prompt |
| Malicious instructions inside documents | Treat text as data; the model has no workflow tools |
| Outdated sources | Show version and date; prefer current documents |
| Sensitive data | Approved model provider, limited retention, access logging |

## Evaluation

Use a small set of fictional questions with known sources. Measure citation accuracy, missing
information and the number of Editor corrections. Start with one country and one template.