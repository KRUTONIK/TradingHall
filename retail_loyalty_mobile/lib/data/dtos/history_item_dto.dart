import 'package:retail_loyalty_mobile/data/dtos/json_read.dart';

class HistoryItemDto {
  final String id;
  final int customerId;
  final int? purchaseId;
  final String operationType;
  final double amount;
  final double balanceBefore;
  final double balanceAfter;
  final String source;
  final String description;
  final String? performedBy;
  final String? performedRole;
  final DateTime createdAt;

  const HistoryItemDto({
    required this.id,
    required this.customerId,
    required this.purchaseId,
    required this.operationType,
    required this.amount,
    required this.balanceBefore,
    required this.balanceAfter,
    required this.source,
    required this.description,
    required this.performedBy,
    required this.performedRole,
    required this.createdAt,
  });

  factory HistoryItemDto.fromJson(Map<String, dynamic> json) => HistoryItemDto(
        id: JsonRead.string(json, 'id'),
        customerId: JsonRead.integer(json, 'customerId'),
        purchaseId: JsonRead.nullableInteger(json, 'purchaseId'),
        operationType: JsonRead.string(json, 'operationType'),
        amount: JsonRead.decimal(json, 'amount'),
        balanceBefore: JsonRead.decimal(json, 'balanceBefore'),
        balanceAfter: JsonRead.decimal(json, 'balanceAfter'),
        source: JsonRead.string(json, 'source'),
        description: JsonRead.string(json, 'description'),
        performedBy: JsonRead.nullableString(json, 'performedBy'),
        performedRole: JsonRead.nullableString(json, 'performedRole'),
        createdAt: JsonRead.dateTime(json, 'createdAt'),
      );
}
