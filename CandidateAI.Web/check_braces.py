import sys

def check_file(filepath):
    with open(filepath, 'r') as f:
        lines = f.readlines()
        
    stack = []
    for i, line in enumerate(lines):
        line_num = i + 1
        for char_idx, char in enumerate(line):
            if char == '{':
                stack.append((line_num, char_idx))
            elif char == '}':
                if not stack:
                    print(f"Error: Unmatched '}}' at line {line_num}")
                else:
                    stack.pop()
                    
    if stack:
        print("Error: Unmatched '{' at the following locations:")
        for line_num, char_idx in stack:
            print(f"  Line {line_num} (char {char_idx})")
    else:
        print("All braces are balanced!")

check_file(sys.argv[1])
