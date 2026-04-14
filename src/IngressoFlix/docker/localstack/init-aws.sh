#!/bin/bash
# Inicializa recursos AWS simulados no LocalStack

echo ">>> Criando recursos AWS no LocalStack..."

# SQS — fila para notificações de compra
awslocal sqs create-queue --queue-name ingressoflix-purchases --region us-east-1

# SNS — tópico para eventos de domínio
awslocal sns create-topic --name ingressoflix-domain-events --region us-east-1

# S3 — bucket para armazenar QR codes de ingressos
awslocal s3 mb s3://ingressoflix-tickets --region us-east-1

# Secrets Manager — simula segredos de produção
awslocal secretsmanager create-secret \
  --name ingressoflix/db-password \
  --secret-string '{"password":"ingressoflix123"}' \
  --region us-east-1

echo ">>> LocalStack inicializado com sucesso."

