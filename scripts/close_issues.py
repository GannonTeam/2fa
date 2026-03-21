import os
import glob
import re
import subprocess
import time

base_dir = r"c:\Users\gentr_hc1i7iq\IdeaProjects\2-FAforDigitalTwin\handoffs"
reports = glob.glob(os.path.join(base_dir, "GH-*", "ship-report.md"))

closed_issues = []

for report_path in reports:
    with open(report_path, 'r', encoding='utf-8') as f:
        content = f.read()
    
    # Check if verdict is PASS
    if not re.search(r'(?i)verdict.*?(?::|)\s*PASS', content):
        continue
        
    issue_num_match = re.search(r'GH-(\d+)', report_path)
    if not issue_num_match:
        continue
    issue_num = int(issue_num_match.group(1))
    
    date_match = re.search(r'(?i)date:.*?\s*(.+)', content)
    date = date_match.group(1).strip() if date_match else "Unknown Date"
    
    agent_match = re.search(r'(?i)agent:.*?\s*(.+)', content)
    agent = agent_match.group(1).strip() if agent_match else "Unknown Agent"
    
    ac_match = re.search(r'##\s*(?:Requirements Verification|Acceptance Criteria).*?\n(.*?)(?=\n##\s|$)', content, re.DOTALL | re.IGNORECASE)
    ac_text = ac_match.group(1).strip() if ac_match else "No AC data found."
    
    notes_match = re.search(r'##\s*Notes.*?\n(.*?)(?=\n##\s|$)', content, re.DOTALL | re.IGNORECASE)
    notes_text = notes_match.group(1).strip() if notes_match else "None"
    
    summary_match = re.search(r'##\s*(?:Summary|Rationale).*?\n(.*)$', content, re.DOTALL | re.IGNORECASE)
    rationale_text = summary_match.group(1).strip() if summary_match else "None"
    
    comment = f"""## Issue Closure Summary

**Verdict:** PASS
**Date:** {date}
**Agent:** {agent}

### Acceptance Criteria Status
{ac_text}

### Notes
{notes_text}

### Rationale for Closure
{rationale_text}

---
This issue is now closed as all criteria are met or justified."""

    try:
        # Check if already closed
        state_res = subprocess.run(["gh", "issue", "view", str(issue_num), "--json", "state", "--jq", ".state"], check=True, capture_output=True, text=True, encoding="utf-8")
        if state_res.stdout.strip() == "CLOSED":
            print(f"GH-{issue_num} is already CLOSED, skipping.")
            continue
            
        tmp_file = f"comment_{issue_num}.md"
        with open(tmp_file, "w", encoding="utf-8") as f:
            f.write(comment)
            
        subprocess.run(["gh", "issue", "comment", str(issue_num), "--body-file", tmp_file], check=True, capture_output=True, text=True, encoding="utf-8")
        
        print(f"Closing GH-{issue_num}...")
        subprocess.run(["gh", "issue", "edit", str(issue_num), "--add-label", "completed"], check=True, capture_output=True, text=True, encoding="utf-8")
        subprocess.run(["gh", "issue", "close", str(issue_num)], check=True, capture_output=True, text=True, encoding="utf-8")
        
        print(f"GH-{issue_num} closed successfully.")
        
        title = f"Unknown Title"
        try:
            res = subprocess.run(["gh", "issue", "view", str(issue_num), "--json", "title", "--jq", ".title"], capture_output=True, text=True, check=True, encoding="utf-8")
            title = res.stdout.strip()
        except subprocess.CalledProcessError as e:
            print(f"Failed to get title for GH-{issue_num}: {e.stderr}")
            pass

        closed_issues.append(f"- GH-{issue_num}: {title} (Verdict: PASS)")
    except subprocess.CalledProcessError as e:
        print(f"Error processing GH-{issue_num}: {e.stderr}")

    
    try:
        os.remove(tmp_file)
    except:
        pass
    
    time.sleep(1)

print("\nClosed Issues:")
print("\n".join(closed_issues))
