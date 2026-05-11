import 'package:equatable/equatable.dart';
import 'package:retail_loyalty_mobile/domain/models/customer.dart';
import 'package:retail_loyalty_mobile/domain/models/history_item.dart';

class ProfileData extends Equatable {
  final Customer customer;
  final List<BonusHistoryItem> history;

  const ProfileData({required this.customer, required this.history});

  @override
  List<Object?> get props => [customer, history];
}
