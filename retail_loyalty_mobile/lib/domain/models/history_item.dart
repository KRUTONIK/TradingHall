import 'package:equatable/equatable.dart';

class BonusHistoryItem extends Equatable {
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

  const BonusHistoryItem({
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

  bool get isPositive => amount > 0;

  @override
  List<Object?> get props => [
        id,
        customerId,
        purchaseId,
        operationType,
        amount,
        balanceBefore,
        balanceAfter,
        source,
        description,
        performedBy,
        performedRole,
        createdAt,
      ];
}
