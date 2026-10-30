"""Create a private local CA and an IP certificate for the LAN webcam server."""
import argparse
from datetime import datetime, timedelta, timezone
from ipaddress import ip_address
from pathlib import Path

from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.x509.oid import ExtendedKeyUsageOID, NameOID

parser = argparse.ArgumentParser()
parser.add_argument("address", type=ip_address)
args = parser.parse_args()
directory = Path(__file__).resolve().parent.parent / "tmp/native/lan-tls"
public = directory / "public"
public.mkdir(parents=True, exist_ok=True)
now = datetime.now(timezone.utc)
ca_key_path = directory / "ca.key"
ca_cert_path = public / "ai-camera-root-ca.crt"

def write_key(key, path):
    path.write_bytes(key.private_bytes(serialization.Encoding.PEM,
                                     serialization.PrivateFormat.PKCS8,
                                     serialization.NoEncryption()))

if ca_key_path.exists() and ca_cert_path.exists():
    ca_key = serialization.load_pem_private_key(ca_key_path.read_bytes(), password=None)
    ca_cert = x509.load_pem_x509_certificate(ca_cert_path.read_bytes())
else:
    ca_key = rsa.generate_private_key(public_exponent=65537, key_size=3072)
    ca_name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "AI Camera Local Development CA")])
    ca_cert = (x509.CertificateBuilder().subject_name(ca_name).issuer_name(ca_name)
               .public_key(ca_key.public_key()).serial_number(x509.random_serial_number())
               .not_valid_before(now - timedelta(minutes=5)).not_valid_after(now + timedelta(days=365))
               .add_extension(x509.BasicConstraints(ca=True, path_length=0), critical=True)
               .add_extension(x509.KeyUsage(digital_signature=True, content_commitment=False,
                    key_encipherment=False, data_encipherment=False, key_agreement=False,
                    key_cert_sign=True, crl_sign=True, encipher_only=False, decipher_only=False), critical=True)
               .add_extension(x509.SubjectKeyIdentifier.from_public_key(ca_key.public_key()), critical=False)
               .sign(ca_key, hashes.SHA256()))
    write_key(ca_key, ca_key_path)
    ca_cert_path.write_bytes(ca_cert.public_bytes(serialization.Encoding.PEM))

server_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
server_name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, str(args.address))])
server_cert = (x509.CertificateBuilder().subject_name(server_name).issuer_name(ca_cert.subject)
               .public_key(server_key.public_key()).serial_number(x509.random_serial_number())
               .not_valid_before(now - timedelta(minutes=5)).not_valid_after(now + timedelta(days=90))
               .add_extension(x509.BasicConstraints(ca=False, path_length=None), critical=True)
               .add_extension(x509.SubjectAlternativeName([
                   x509.IPAddress(args.address), x509.DNSName("localhost"),
                   x509.IPAddress(ip_address("127.0.0.1"))]), critical=False)
               .add_extension(x509.ExtendedKeyUsage([ExtendedKeyUsageOID.SERVER_AUTH]), critical=False)
               .add_extension(x509.AuthorityKeyIdentifier.from_issuer_public_key(ca_key.public_key()), critical=False)
               .sign(ca_key, hashes.SHA256()))
write_key(server_key, directory / "server.key")
(directory / "server.crt").write_bytes(server_cert.public_bytes(serialization.Encoding.PEM))
print("Certificate ready for", args.address)
print("Local CA SHA256:", ca_cert.fingerprint(hashes.SHA256()).hex())
