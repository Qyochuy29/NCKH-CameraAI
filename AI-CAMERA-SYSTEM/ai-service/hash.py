import bcrypt
# cost 12
hash = bcrypt.hashpw(b'admin123', bcrypt.gensalt(12)).decode('utf-8')
print(hash)
